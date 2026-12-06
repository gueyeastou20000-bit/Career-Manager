namespace Carreer_manager.Contracts.DTOs;

public sealed record SessionDto(Guid SessionId, Guid UserId, DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt, DateTimeOffset LastActivityAt, DateTimeOffset? RevokedAt, string DeviceName, bool IsActive, bool IsExpired);
