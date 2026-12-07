using System.Net;

namespace Carreer_manager.Services.AI.Abstractions;

public enum AiProviderErrorCode
{
    Configuration,
    AuthenticationFailed,
    AccessDenied,
    RateLimited,
    InsufficientCredits,
    RemoteServerError,
    RequestTimedOut,
    NetworkUnavailable,
    InvalidResponse,
    EmptyResponse,
    ProviderFailure
}

/// <summary>Erreur exploitable sans exposer la clé, les en-têtes ni le corps brut du fournisseur.</summary>
public sealed class AiProviderException : Exception
{
    public AiProviderException(
        AiProviderErrorCode errorCode,
        string message,
        HttpStatusCode? statusCode = null)
        : base(message)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
    }

    public AiProviderErrorCode ErrorCode { get; }

    public HttpStatusCode? StatusCode { get; }
}
