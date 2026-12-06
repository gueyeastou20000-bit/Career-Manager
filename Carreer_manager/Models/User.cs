using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Models;

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? OrganizationId { get; set; }
    public Guid? LinkedPlayerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? PhotoPath { get; set; }
    public DateTimeOffset? PhotoUpdatedAt { get; set; }
    public UserRole Role { get; set; } = UserRole.Player;
    /// <summary>Canonical M3 value; null means the row predates M3.</summary>
    public UserRole? CanonicalRole { get; set; }
    /// <summary>Legacy M2/M4 role, when an exact symbolic equivalent exists.</summary>
    public Carreer_manager.Enums.UserRole? LegacyRole { get; set; }
    public AccountStatus Status { get; set; } = AccountStatus.PendingValidation;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset? EmailVerifiedAt { get; set; }
    public bool IsActive
    {
        get => Status == AccountStatus.Active;
        set => Status = value ? AccountStatus.Active : AccountStatus.Suspended;
    }
}
