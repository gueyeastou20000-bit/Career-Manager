namespace Carreer_manager.Models;

/// <summary>
/// Session utilisateur persistée avec expiration, renouvellement et révocation.
/// </summary>
public sealed class UserSession
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string SessionToken { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset LastActivityAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RevokedAt { get; set; }
    public string DeviceName { get; set; } = Environment.MachineName;

    public bool IsRevoked => RevokedAt.HasValue;

    public bool IsExpired(DateTimeOffset? referenceTime = null)
        => (referenceTime ?? DateTimeOffset.UtcNow) >= ExpiresAt;

    public bool IsValid(DateTimeOffset? referenceTime = null)
        => !IsRevoked && !IsExpired(referenceTime);
}
