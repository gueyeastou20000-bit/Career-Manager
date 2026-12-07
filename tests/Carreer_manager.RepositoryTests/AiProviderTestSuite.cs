using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Configuration;
using Carreer_manager.Services.AI.Models;
using Carreer_manager.Services.AI.Providers;

namespace Carreer_manager.RepositoryTests;

internal static class AiProviderTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        string? previousApiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
        Environment.SetEnvironmentVariable("OPENROUTER_API_KEY", "synthetic-test-key");
        try
        {
            check("OpenRouter construit le payload Gemini et l’authentification Bearer", RequestPayloadAndGeminiSelection);
            check("OpenRouter utilise l’identifiant Gemma configurable", GemmaSelection);
            check("OpenRouter désérialise le texte et les métadonnées", ValidResponse);
            check("OpenRouter traite une réponse vide", EmptyResponse);
            check("OpenRouter refuse une clé absente sans émettre de requête", () => WithApiKey(null, MissingKey));
            check("OpenRouter masque une clé Bearer mal formée", () => WithApiKey("synthetic\r\nbad-key", MalformedKey));
            check("OpenRouter classe une erreur HTTP 401 sans détail brut", Unauthorized);
            check("OpenRouter classe une erreur HTTP 403", Forbidden);
            check("OpenRouter classe une erreur HTTP 429", RateLimited);
            check("OpenRouter classe les erreurs HTTP 5xx", ServerFailure);
            check("OpenRouter analyse aussi les erreurs dans une réponse HTTP 200", EmbeddedProviderError);
            check("OpenRouter ne divulgue pas la clé dans une erreur de génération", SecretIsNotExposed);
            check("OpenRouter respecte l’annulation demandée par l’appelant", CallerCancellation);
            check("OpenRouter distingue le timeout configuré de l’annulation", RequestTimeout);
            check("OpenRouter accepte l’URL officielle et construit le chemin d’API", OfficialBaseUrlAccepted);
            check("OpenRouter refuse un sous-domaine ressemblant à l’hôte officiel", () => BaseUrlRejected("https://openrouter.ai.attacker.example/"));
            check("OpenRouter refuse un hôte tiers", () => BaseUrlRejected("https://attacker.example/"));
            check("OpenRouter refuse les identifiants dans l’URL", () => BaseUrlRejected("https://user:secret@openrouter.ai/api/v1/"));
            check("OpenRouter refuse un port non standard", () => BaseUrlRejected("https://openrouter.ai:8443/api/v1/"));
            check("OpenRouter refuse une query string", () => BaseUrlRejected("https://openrouter.ai/api/v1/?target=other"));
            check("OpenRouter refuse un fragment", () => BaseUrlRejected("https://openrouter.ai/api/v1/#section"));
            check("Une configuration invalide n’émet aucune requête", InvalidConfigurationDoesNotSendRequest);
            check("OpenRouter classe un JSON malformé comme InvalidResponse", MalformedJsonResponse);
            check("OpenRouter classe un contenu inattendu comme InvalidResponse", UnexpectedContentFormat);
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENROUTER_API_KEY", previousApiKey);
        }
    }

    private static void OfficialBaseUrlAccepted()
    {
        var options = new OpenRouterOptions { BaseUrl = "https://OPENROUTER.AI/api/v1/" };
        options.Validate();
        Assert(
            options.GetChatCompletionsUri() == new Uri("https://openrouter.ai/api/v1/chat/completions"),
            "Le chemin de Chat Completions n’est pas construit correctement.");
    }

    private static void BaseUrlRejected(string baseUrl)
    {
        bool rejected = false;
        try
        {
            new OpenRouterOptions { BaseUrl = baseUrl }.Validate();
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        Assert(rejected, $"L’URL non approuvée a été acceptée : {baseUrl}");
    }

    private static void InvalidConfigurationDoesNotSendRequest()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(
            JsonResponse(HttpStatusCode.OK, ValidPayload("should not run"))));
        using var client = NewHttpClient(handler);
        bool rejected = false;

        try
        {
            _ = new OpenRouterAiProvider(
                client,
                new OpenRouterOptions { BaseUrl = "https://attacker.example/" });
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        Assert(rejected, "Le provider aurait dû rejeter la configuration avant l’envoi.");
        Assert(handler.RequestCount == 0, "Une requête a été émise avec une destination invalide.");
    }

    private static void MalformedJsonResponse()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(
            JsonResponse(HttpStatusCode.OK, "{\"choices\":[")));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        AiProviderException error = ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());

        Assert(error.ErrorCode == AiProviderErrorCode.InvalidResponse, "Le JSON malformé n’a pas été classé InvalidResponse.");
    }

    private static void UnexpectedContentFormat()
    {
        const string body = "{\"choices\":[{\"message\":{\"content\":{\"type\":\"text\",\"text\":\"unexpected\"}}}]}";
        using var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, body)));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        AiProviderException error = ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());

        Assert(error.ErrorCode == AiProviderErrorCode.InvalidResponse, "Le contenu au format inattendu n’a pas été classé InvalidResponse.");
    }

    private static void WithApiKey(string? value, Action test)
    {
        string? previousApiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
        Environment.SetEnvironmentVariable("OPENROUTER_API_KEY", value);
        try
        {
            test();
        }
        finally
        {
            Environment.SetEnvironmentVariable("OPENROUTER_API_KEY", previousApiKey);
        }
    }

    private static void RequestPayloadAndGeminiSelection()
    {
        string? body = null;
        string? authorization = null;
        string? contentType = null;
        HttpMethod? method = null;
        Uri? uri = null;

        using var handler = new StubHandler(async (request, token) =>
        {
            method = request.Method;
            uri = request.RequestUri;
            authorization = request.Headers.Authorization?.ToString();
            contentType = request.Content?.Headers.ContentType?.MediaType;
            body = await request.Content!.ReadAsStringAsync(token);
            return JsonResponse(HttpStatusCode.OK, ValidPayload("Gemini test answer"));
        });
        using var client = NewHttpClient(handler);
        var options = new OpenRouterOptions { DefaultModel = AiModelFamily.Gemini };
        var provider = new OpenRouterAiProvider(client, options);
        var requestModel = new AiChatRequest(
        [
            new AiChatMessage(AiMessageRole.System, "Follow the test instruction."),
            new AiChatMessage(AiMessageRole.User, "Hello from a fake handler.")
        ],
        maxTokens: 48);

        AiChatResponse result = provider.SendAsync(requestModel).GetAwaiter().GetResult();
        Assert(result.Content == "Gemini test answer", "Le contenu reçu ne correspond pas.");
        Assert(method == HttpMethod.Post, "La méthode HTTP n’est pas POST.");
        Assert(uri == new Uri("https://openrouter.ai/api/v1/chat/completions"), "L’URL de Chat Completions est incorrecte.");
        Assert(authorization == "Bearer synthetic-test-key", "L’en-tête Bearer n’a pas été défini.");
        Assert(contentType == "application/json", "Le type de contenu n’est pas application/json.");

        using JsonDocument json = JsonDocument.Parse(body ?? throw new InvalidOperationException("Le corps JSON n’a pas été capturé."));
        JsonElement root = json.RootElement;
        Assert(root.GetProperty("model").GetString() == OpenRouterOptions.DefaultGeminiModelId, "Le modèle Gemini par défaut est incorrect.");
        Assert(root.GetProperty("max_tokens").GetInt32() == 48, "max_tokens n’a pas été sérialisé.");
        JsonElement[] messages = root.GetProperty("messages").EnumerateArray().ToArray();
        Assert(messages.Length == 2, "Le nombre de messages est incorrect.");
        Assert(messages[0].GetProperty("role").GetString() == "system", "Le rôle system est incorrect.");
        Assert(messages[1].GetProperty("role").GetString() == "user", "Le rôle user est incorrect.");
    }

    private static void GemmaSelection()
    {
        string? body = null;
        using var handler = new StubHandler(async (request, token) =>
        {
            body = await request.Content!.ReadAsStringAsync(token);
            return JsonResponse(HttpStatusCode.OK, ValidPayload("Gemma test answer"));
        });
        using var client = NewHttpClient(handler);
        var options = new OpenRouterOptions
        {
            DefaultModel = AiModelFamily.Gemma4_31B,
            Gemma4ModelId = "google/gemma-4-31b-it"
        };
        var provider = new OpenRouterAiProvider(client, options);

        provider.SendAsync(new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult();

        using JsonDocument json = JsonDocument.Parse(body!);
        Assert(json.RootElement.GetProperty("model").GetString() == "google/gemma-4-31b-it", "L’identifiant Gemma configuré n’a pas été envoyé.");
    }

    private static void ValidResponse()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(
            JsonResponse(HttpStatusCode.OK,
                "{\"id\":\"gen-test-123\",\"model\":\"google/gemini-resolved\",\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"Réponse valide\"}}]}")));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        AiChatResponse response = provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult();

        Assert(response.Content == "Réponse valide", "Le texte assistant est incorrect.");
        Assert(response.RequestId == "gen-test-123", "L’identifiant de requête est incorrect.");
        Assert(response.Model.Id == "google/gemini-resolved", "L’ID du modèle retourné n’a pas été lu.");
        Assert(response.Model.Family == AiModelFamily.Gemini, "La famille de modèle n’a pas été conservée.");
    }

    private static void EmptyResponse()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(
            JsonResponse(HttpStatusCode.OK, "{\"choices\":[]}")));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        AiProviderException error = ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());

        Assert(error.ErrorCode == AiProviderErrorCode.EmptyResponse, "La réponse vide n’a pas été classée.");
    }

    private static void MissingKey()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(
            JsonResponse(HttpStatusCode.OK, ValidPayload("should not run"))));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        AiProviderException error = ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());

        Assert(error.ErrorCode == AiProviderErrorCode.Configuration, "La clé absente n’a pas été classée en configuration.");
        Assert(handler.RequestCount == 0, "Une requête a été émise alors que la clé manque.");
    }

    private static void MalformedKey()
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(
            JsonResponse(HttpStatusCode.OK, ValidPayload("should not run"))));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        AiProviderException error = ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());

        Assert(error.ErrorCode == AiProviderErrorCode.Configuration, "La clé Bearer mal formée n’a pas été classée en configuration.");
        Assert(!error.ToString().Contains("synthetic\r\nbad-key", StringComparison.Ordinal), "La clé mal formée a été divulguée.");
        Assert(handler.RequestCount == 0, "Une requête a été émise avec une clé mal formée.");
    }

    private static void Unauthorized()
    {
        AiProviderException error = SendHttpError(HttpStatusCode.Unauthorized);
        Assert(error.ErrorCode == AiProviderErrorCode.AuthenticationFailed, "HTTP 401 n’a pas été classé comme erreur d’authentification.");
        Assert(error.StatusCode == HttpStatusCode.Unauthorized, "Le statut HTTP 401 n’est pas conservé.");
        Assert(!error.Message.Contains("synthetic-test-key", StringComparison.Ordinal), "La clé de test apparaît dans le message d’erreur.");
    }

    private static void Forbidden()
    {
        AiProviderException error = SendHttpError(HttpStatusCode.Forbidden);
        Assert(error.ErrorCode == AiProviderErrorCode.AccessDenied, "HTTP 403 n’a pas été classé comme refus d’accès.");
    }

    private static void RateLimited()
    {
        AiProviderException error = SendHttpError(HttpStatusCode.TooManyRequests);
        Assert(error.ErrorCode == AiProviderErrorCode.RateLimited, "HTTP 429 n’a pas été classé comme limitation de débit.");
    }

    private static void ServerFailure()
    {
        AiProviderException error = SendHttpError(HttpStatusCode.ServiceUnavailable);
        Assert(error.ErrorCode == AiProviderErrorCode.RemoteServerError, "HTTP 503 n’a pas été classé comme erreur serveur.");
    }

    private static void EmbeddedProviderError()
    {
        const string testKey = "synthetic-test-key";
        string body = "{\"error\":{\"code\":429,\"message\":\"echo " + testKey + "\"}}";
        using var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, body)));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        AiProviderException error = ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());

        Assert(error.ErrorCode == AiProviderErrorCode.RateLimited, "L’erreur intégrée HTTP 200 n’a pas été classée.");
        Assert(!error.ToString().Contains(testKey, StringComparison.Ordinal), "La clé de test a été divulguée par l’erreur intégrée.");
    }

    private static void SecretIsNotExposed()
    {
        const string testKey = "synthetic-test-key";
        string body = "{\"error\":{\"code\":\"not-an-http-code\",\"message\":\"echo " + testKey + "\"}}";
        using var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse(HttpStatusCode.OK, body)));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        AiProviderException error = ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());

        Assert(error.ErrorCode == AiProviderErrorCode.ProviderFailure, "L’erreur de génération n’a pas été classée.");
        Assert(!error.ToString().Contains(testKey, StringComparison.Ordinal), "La clé a été divulguée dans ToString().");
    }

    private static void CallerCancellation()
    {
        using var handler = new StubHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("Ce chemin ne doit pas être atteint.");
        });
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        try
        {
            provider.SendAsync(
                new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]),
                cancellation.Token).GetAwaiter().GetResult();
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            return;
        }

        throw new InvalidOperationException("L’annulation de l’appelant n’a pas été propagée.");
    }

    private static void RequestTimeout()
    {
        using var handler = new StubHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            throw new InvalidOperationException("Ce chemin ne doit pas être atteint.");
        });
        using var client = NewHttpClient(handler);
        var options = new OpenRouterOptions { RequestTimeout = TimeSpan.FromMilliseconds(100) };
        var provider = new OpenRouterAiProvider(client, options);

        AiProviderException error = ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());

        Assert(error.ErrorCode == AiProviderErrorCode.RequestTimedOut, "Le timeout n’a pas été distingué de l’annulation.");
    }

    private static AiProviderException SendHttpError(HttpStatusCode statusCode)
    {
        using var handler = new StubHandler((_, _) => Task.FromResult(JsonResponse(
            statusCode,
            "{\"error\":{\"message\":\"synthetic provider detail\"}}")));
        using var client = NewHttpClient(handler);
        var provider = new OpenRouterAiProvider(client, new OpenRouterOptions());

        return ExpectProviderError(() => provider.SendAsync(
            new AiChatRequest([new AiChatMessage(AiMessageRole.User, "Test")]))
            .GetAwaiter().GetResult());
    }

    private static HttpClient NewHttpClient(HttpMessageHandler handler) => new(handler)
    {
        Timeout = Timeout.InfiniteTimeSpan
    };

    private static HttpResponseMessage JsonResponse(HttpStatusCode statusCode, string body) => new(statusCode)
    {
        Content = new StringContent(body, Encoding.UTF8, "application/json")
    };

    private static string ValidPayload(string content) =>
        "{\"id\":\"test-id\",\"model\":\"test-model\",\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":" +
        JsonSerializer.Serialize(content) + "}}]}";

    private static AiProviderException ExpectProviderError(Action action)
    {
        try
        {
            action();
        }
        catch (AiProviderException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("Le provider aurait dû retourner une AiProviderException.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class StubHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responseFactory)
        : HttpMessageHandler
    {
        private int _requestCount;

        public int RequestCount => Volatile.Read(ref _requestCount);

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requestCount);
            return responseFactory(request, cancellationToken);
        }
    }
}
