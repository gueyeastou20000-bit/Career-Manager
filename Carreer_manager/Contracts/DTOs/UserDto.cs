using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Contracts.DTOs;

public sealed record UserDto(
    Guid Id,
    string FullName,
    string Email,
    UserRole Role,
    AccountStatus Status,
    Guid? LinkedPlayerId,
    Guid? OrganizationId = null,
    string? PhotoPath = null,
    DateTimeOffset CreatedAt = default,
    DateTimeOffset? LastLoginAt = null,
    DateTimeOffset? EmailVerifiedAt = null
)
{
    public bool IsActive => Status == AccountStatus.Active;
}
