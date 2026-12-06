namespace Carreer_manager.Models;

/// <summary>
/// Rattachement explicite N-N entre un utilisateur et un club.
/// </summary>
public sealed class UserClubMembership
{
    public Guid UserId { get; set; }
    public Guid ClubId { get; set; }
    public bool IsPrimary { get; set; }
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;
}
