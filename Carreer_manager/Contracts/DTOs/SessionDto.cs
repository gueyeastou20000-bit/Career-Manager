namespace Carreer_manager.Contracts.DTOs;

public sealed record SessionDto(
    Guid SessionId,
    Guid UserId,
    DateTimeOffset CreatedAt,
    DateTimeOffset ExpiresAt,
    DateTimeOffset LastActivityAt,
    DateTimeOffset? RevokedAt,
    string DeviceName,
    bool IsActive,
    bool IsExpired
)
{
    public TimeSpan RemainingTime
    {
        get
        {
            var remaining = ExpiresAt - DateTimeOffset.UtcNow;
            return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
        }
    }
}
