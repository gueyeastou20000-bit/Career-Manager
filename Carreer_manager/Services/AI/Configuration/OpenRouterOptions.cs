using Carreer_manager.Services.AI.Models;

namespace Carreer_manager.Services.AI.Configuration;

public sealed class OpenRouterOptions
{
    public const string DefaultBaseUrl = "https://openrouter.ai/api/v1/";
    public const string DefaultGeminiModelId = "google/gemini-3.1-flash-lite";
    public const string DefaultGemmaModelId = "google/gemma-4-31b-it";

    public string BaseUrl { get; init; } = DefaultBaseUrl;

    public string GeminiModelId { get; init; } = DefaultGeminiModelId;

    public string Gemma4ModelId { get; init; } = DefaultGemmaModelId;

    public AiModelFamily DefaultModel { get; init; } = AiModelFamily.Gemini;

    public TimeSpan RequestTimeout { get; init; } = TimeSpan.FromSeconds(60);

    public static OpenRouterOptions FromEnvironment()
    {
        string? selectedModel = Environment.GetEnvironmentVariable("OPENROUTER_DEFAULT_MODEL");
        AiModelFamily family = selectedModel?.Trim().ToLowerInvariant() switch
        {
            null or "" or "gemini" => AiModelFamily.Gemini,
            "gemma4_31b" or "gemma4-31b" or "gemma" => AiModelFamily.Gemma4_31B,
            _ => throw new ArgumentException(
                "OPENROUTER_DEFAULT_MODEL doit valoir Gemini ou Gemma4_31B.",
                "OPENROUTER_DEFAULT_MODEL")
        };

        int timeoutSeconds = 60;
        string? timeoutValue = Environment.GetEnvironmentVariable("OPENROUTER_TIMEOUT_SECONDS");
        if (!string.IsNullOrWhiteSpace(timeoutValue) &&
            (!int.TryParse(timeoutValue, out timeoutSeconds) || timeoutSeconds <= 0))
        {
            throw new ArgumentException(
                "OPENROUTER_TIMEOUT_SECONDS doit être un entier strictement positif.",
                "OPENROUTER_TIMEOUT_SECONDS");
        }

        return new OpenRouterOptions
        {
            BaseUrl = Environment.GetEnvironmentVariable("OPENROUTER_BASE_URL") ?? DefaultBaseUrl,
            GeminiModelId = Environment.GetEnvironmentVariable("OPENROUTER_GEMINI_MODEL_ID") ?? DefaultGeminiModelId,
            Gemma4ModelId = Environment.GetEnvironmentVariable("OPENROUTER_GEMMA_MODEL_ID") ?? DefaultGemmaModelId,
            DefaultModel = family,
            RequestTimeout = TimeSpan.FromSeconds(timeoutSeconds)
        };
    }

    public void Validate()
    {
        if (!Uri.TryCreate(BaseUrl, UriKind.Absolute, out Uri? baseUri) ||
            !string.Equals(baseUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(baseUri.Host, "openrouter.ai", StringComparison.OrdinalIgnoreCase) ||
            baseUri.Port != 443 ||
            !string.IsNullOrEmpty(baseUri.UserInfo) ||
            !string.IsNullOrEmpty(baseUri.Query) ||
            !string.IsNullOrEmpty(baseUri.Fragment) ||
            !string.Equals(baseUri.AbsolutePath.TrimEnd('/'), "/api/v1", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "BaseUrl doit cibler l’API HTTPS officielle OpenRouter sur le port 443, sans identifiants, query ni fragment.",
                nameof(BaseUrl));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(GeminiModelId);
        ArgumentException.ThrowIfNullOrWhiteSpace(Gemma4ModelId);

        if (!Enum.IsDefined(DefaultModel))
            throw new ArgumentOutOfRangeException(nameof(DefaultModel));
        if (RequestTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(RequestTimeout));
    }

    public AiModelInfo SelectModel()
    {
        Validate();
        return DefaultModel switch
        {
            AiModelFamily.Gemini => new AiModelInfo(GeminiModelId.Trim(), "Google via OpenRouter", DefaultModel),
            AiModelFamily.Gemma4_31B => new AiModelInfo(Gemma4ModelId.Trim(), "Google via OpenRouter", DefaultModel),
            _ => throw new ArgumentOutOfRangeException(nameof(DefaultModel))
        };
    }

    public Uri GetChatCompletionsUri()
    {
        Validate();
        return new Uri($"{BaseUrl.TrimEnd('/')}/chat/completions", UriKind.Absolute);
    }
}
