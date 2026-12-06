using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Compte utilisateur persisté en base SQLite.
/// </summary>
public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>
    /// Club ou organisation principale de rattachement (référence Clubs.Id).
    /// </summary>
    public Guid? OrganizationId { get; set; }

    /// <summary>
    /// Fiche joueur associée lorsque le rôle est Player (référence Players.Id).
    /// </summary>
    public Guid? LinkedPlayerId { get; set; }

    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string? PhotoPath { get; set; }
    public DateTimeOffset? PhotoUpdatedAt { get; set; }
    public UserRole Role { get; set; } = UserRole.Player;
    public AccountStatus Status { get; set; } = AccountStatus.PendingValidation;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastLoginAt { get; set; }
    public DateTimeOffset? EmailVerifiedAt { get; set; }

    /// <summary>
    /// Compatibilité avec les modules existants : vrai uniquement si le compte est actif.
    /// </summary>
    public bool IsActive
    {
        get => Status == AccountStatus.Active;
        set => Status = value ? AccountStatus.Active : AccountStatus.Suspended;
    }
}
