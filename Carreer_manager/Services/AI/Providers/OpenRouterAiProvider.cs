using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Configuration;
using Carreer_manager.Services.AI.Models;

namespace Carreer_manager.Services.AI.Providers;

/// <summary>Adaptateur HTTP OpenRouter pour l’endpoint Chat Completions.</summary>
/// <remarks>L’instance HttpClient est empruntée et reste à la charge du créateur du provider.</remarks>
public sealed class OpenRouterAiProvider : IAiProvider
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient _httpClient;
    private readonly OpenRouterOptions _options;
    private readonly Func<string?> _apiKeyResolver;
    private readonly Func<string?> _modelOverrideResolver;

    /// <param name="apiKeyResolver">Source de la clé (par défaut : variable OPENROUTER_API_KEY).</param>
    /// <param name="modelOverrideResolver">Modèle choisi par l'utilisateur ; ignoré s'il est vide ou invalide.</param>
    public OpenRouterAiProvider(
        HttpClient httpClient,
        OpenRouterOptions options,
        Func<string?>? apiKeyResolver = null,
        Func<string?>? modelOverrideResolver = null)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _options.Validate();
        _apiKeyResolver = apiKeyResolver ?? (static () => Environment.GetEnvironmentVariable("OPENROUTER_API_KEY"));
        _modelOverrideResolver = modelOverrideResolver ?? (static () => null);
    }

    public async Task<AiChatResponse> SendAsync(
        AiChatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        string? apiKey = _apiKeyResolver();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AiProviderException(
                AiProviderErrorCode.Configuration,
                "Aucune clé OpenRouter n’est configurée (Paramètres > Intelligence artificielle ou OPENROUTER_API_KEY).");
        }

        AiModelInfo selectedModel = _options.SelectModel();
        string? modelOverride = _modelOverrideResolver()?.Trim();
        if (AiModelCatalog.IsValidModelId(modelOverride))
            selectedModel = selectedModel with { Id = modelOverride! };

        // Modèles gratuits : quotas serrés. Si l'un est saturé ou indisponible, on bascule
        // automatiquement sur le suivant (jamais vers un modèle payant).
        IReadOnlyList<string> candidates = AiModelCatalog.IsFree(selectedModel.Id)
            ? new[] { selectedModel.Id }.Concat(AiModelCatalog.FreeFallbackIds.Where(id => !string.Equals(id, selectedModel.Id, StringComparison.OrdinalIgnoreCase))).ToArray()
            : new[] { selectedModel.Id };
        for (int attempt = 0; ; attempt++)
        {
            try
            {
                return await SendOnceAsync(request, selectedModel with { Id = candidates[attempt] }, apiKey, cancellationToken).ConfigureAwait(false);
            }
            catch (AiProviderException ex) when (attempt + 1 < candidates.Count && IsRetryableOnAnotherModel(ex.ErrorCode))
            {
                // Essai suivant.
            }
        }
    }

    private static bool IsRetryableOnAnotherModel(AiProviderErrorCode code) => code is
        AiProviderErrorCode.RateLimited or AiProviderErrorCode.RemoteServerError or AiProviderErrorCode.ProviderFailure
        or AiProviderErrorCode.EmptyResponse or AiProviderErrorCode.InvalidResponse;

    private async Task<AiChatResponse> SendOnceAsync(
        AiChatRequest request,
        AiModelInfo selectedModel,
        string apiKey,
        CancellationToken cancellationToken)
    {
        var payload = new OpenRouterChatRequest(
            selectedModel.Id,
            request.Messages.Select(static message => new OpenRouterChatMessage(
                message.Role.ToString().ToLowerInvariant(),
                message.Content)).ToArray(),
            request.MaxTokens);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, _options.GetChatCompletionsUri());
        AuthenticationHeaderValue authorization;
        try
        {
            authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        }
        catch (FormatException)
        {
            throw new AiProviderException(
                AiProviderErrorCode.Configuration,
                "OPENROUTER_API_KEY n’a pas un format Bearer valide.");
        }

        httpRequest.Headers.Authorization = authorization;
        httpRequest.Content = new StringContent(
            JsonSerializer.Serialize(payload, SerializerOptions),
            Encoding.UTF8,
            "application/json");

        using var timeoutSource = new CancellationTokenSource(_options.RequestTimeout);
        using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            timeoutSource.Token);

        try
        {
            using HttpResponseMessage response = await _httpClient.SendAsync(
                httpRequest,
                HttpCompletionOption.ResponseHeadersRead,
                linkedSource.Token).ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
                throw CreateStatusException(response.StatusCode);

            await using Stream responseStream = await response.Content
                .ReadAsStreamAsync(linkedSource.Token)
                .ConfigureAwait(false);
            using JsonDocument document = await JsonDocument.ParseAsync(
                responseStream,
                cancellationToken: linkedSource.Token).ConfigureAwait(false);

            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw InvalidResponse();

            if (root.TryGetProperty("error", out JsonElement errorElement))
            {
                HttpStatusCode? embeddedStatus = TryReadStatusCode(errorElement);
                if (embeddedStatus.HasValue)
                    throw CreateStatusException(embeddedStatus.Value);

                throw new AiProviderException(
                    AiProviderErrorCode.ProviderFailure,
                    "OpenRouter a signalé une erreur dans sa réponse.");
            }

            string? content = ExtractAssistantContent(root);
            if (string.IsNullOrWhiteSpace(content))
            {
                throw new AiProviderException(
                    AiProviderErrorCode.EmptyResponse,
                    "OpenRouter n’a retourné aucun contenu exploitable.");
            }

            string? returnedModelId = ReadStringProperty(root, "model");
            string? requestId = ReadStringProperty(root, "id");
            AiModelInfo modelInfo = selectedModel with
            {
                Id = string.IsNullOrWhiteSpace(returnedModelId) ? selectedModel.Id : returnedModelId
            };

            return new AiChatResponse(content, modelInfo, requestId);
        }
        catch (AiProviderException)
        {
            throw;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException)
        {
            throw new AiProviderException(
                AiProviderErrorCode.RequestTimedOut,
                "La requête OpenRouter a dépassé le délai configuré.");
        }
        catch (HttpRequestException)
        {
            throw new AiProviderException(
                AiProviderErrorCode.NetworkUnavailable,
                "La connexion au service OpenRouter a échoué.");
        }
        catch (JsonException)
        {
            throw InvalidResponse();
        }
    }

    private static AiProviderException CreateStatusException(HttpStatusCode statusCode)
    {
        AiProviderErrorCode errorCode = statusCode switch
        {
            HttpStatusCode.Unauthorized => AiProviderErrorCode.AuthenticationFailed,
            HttpStatusCode.Forbidden => AiProviderErrorCode.AccessDenied,
            HttpStatusCode.TooManyRequests => AiProviderErrorCode.RateLimited,
            HttpStatusCode.PaymentRequired => AiProviderErrorCode.InsufficientCredits,
            _ when (int)statusCode >= 500 => AiProviderErrorCode.RemoteServerError,
            _ => AiProviderErrorCode.ProviderFailure
        };

        string safeMessage = errorCode switch
        {
            AiProviderErrorCode.AuthenticationFailed => "OpenRouter a refusé l’authentification.",
            AiProviderErrorCode.AccessDenied => "OpenRouter a refusé l’accès à cette ressource.",
            AiProviderErrorCode.RateLimited => "La limite de requêtes OpenRouter a été atteinte.",
            AiProviderErrorCode.InsufficientCredits => "Le compte OpenRouter ne dispose pas du crédit requis.",
            AiProviderErrorCode.RemoteServerError => "OpenRouter a rencontré une erreur serveur.",
            _ => "OpenRouter a refusé la requête."
        };

        return new AiProviderException(errorCode, safeMessage, statusCode);
    }

    private static HttpStatusCode? TryReadStatusCode(JsonElement errorElement)
    {
        if (errorElement.ValueKind != JsonValueKind.Object ||
            !errorElement.TryGetProperty("code", out JsonElement codeElement) ||
            codeElement.ValueKind != JsonValueKind.Number ||
            !codeElement.TryGetInt32(out int code) ||
            code is < 400 or > 599)
        {
            return null;
        }

        return (HttpStatusCode)code;
    }

    private static string? ExtractAssistantContent(JsonElement root)
    {
        if (!root.TryGetProperty("choices", out JsonElement choices) ||
            choices.ValueKind != JsonValueKind.Array || choices.GetArrayLength() == 0)
        {
            return null;
        }

        JsonElement firstChoice = choices[0];
        if (firstChoice.ValueKind != JsonValueKind.Object ||
            !firstChoice.TryGetProperty("message", out JsonElement message) ||
            message.ValueKind != JsonValueKind.Object ||
            !message.TryGetProperty("content", out JsonElement content))
        {
            return null;
        }

        if (content.ValueKind == JsonValueKind.String)
            return content.GetString();

        // Certains modèles renvoient des blocs de texte au lieu d’une chaîne simple.
        if (content.ValueKind == JsonValueKind.Array)
        {
            var text = new StringBuilder();
            foreach (JsonElement part in content.EnumerateArray())
            {
                if (part.ValueKind == JsonValueKind.String)
                    text.Append(part.GetString());
                else if (part.ValueKind == JsonValueKind.Object &&
                         part.TryGetProperty("text", out JsonElement textPart) &&
                         textPart.ValueKind == JsonValueKind.String)
                    text.Append(textPart.GetString());
            }

            return text.Length == 0 ? null : text.ToString();
        }

        throw InvalidResponse();
    }

    private static string? ReadStringProperty(JsonElement element, string propertyName)
    {
        return element.TryGetProperty(propertyName, out JsonElement value) &&
               value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
    }

    private static AiProviderException InvalidResponse() => new(
        AiProviderErrorCode.InvalidResponse,
        "La réponse d’OpenRouter n’a pas le format attendu.");

    private sealed record OpenRouterChatRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] IReadOnlyList<OpenRouterChatMessage> Messages,
        [property: JsonPropertyName("max_tokens")] int? MaxTokens);

    private sealed record OpenRouterChatMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);
}
