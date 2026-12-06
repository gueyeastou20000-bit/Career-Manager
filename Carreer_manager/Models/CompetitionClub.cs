namespace Carreer_manager.Models;

/// <summary>
/// Participation explicite d'un club à une compétition (coupes, tournois ou championnats).
/// </summary>
public sealed class CompetitionClub
{
    public Guid CompetitionId { get; set; }
    public Guid ClubId { get; set; }
}
