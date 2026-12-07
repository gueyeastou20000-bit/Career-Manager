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

    public OpenRouterAiProvider(
        HttpClient httpClient,
        OpenRouterOptions options)
    {
        _httpClient = httpClient ?? throw new ArgumentNullException(nameof(httpClient));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _options.Validate();
    }

    public async Task<AiChatResponse> SendAsync(
        AiChatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        cancellationToken.ThrowIfCancellationRequested();

        string? apiKey = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AiProviderException(
                AiProviderErrorCode.Configuration,
                "La variable d’environnement OPENROUTER_API_KEY n’est pas configurée.");
        }

        AiModelInfo selectedModel = _options.SelectModel();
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
