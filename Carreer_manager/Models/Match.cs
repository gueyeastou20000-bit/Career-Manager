using Carreer_manager.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Rencontre entre deux équipes, rattachée à une compétition et une saison.
/// La compétition et les clubs appartiennent à d'autres modules : seuls
/// leurs identifiants sont référencés ici.
/// </summary>
public sealed class Match
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Compétition (table Competitions : une ligue pour une saison).</summary>
    public Guid CompetitionId { get; set; }

    /// <summary>Saison au format "2025/2026" ou "2026".</summary>
    public string Season { get; set; } = string.Empty;

    /// <summary>Journée, tour ou phase (facultatif).</summary>
    public string Round { get; set; } = string.Empty;

    /// <summary>Club recevant (table Clubs, module clubs).</summary>
    public Guid HomeClubId { get; set; }

    /// <summary>Club visiteur (table Clubs, module clubs).</summary>
    public Guid AwayClubId { get; set; }

    /// <summary>Équipe du club recevant (ex. "Équipe première", "U19").</summary>
    public string HomeTeamName { get; set; } = string.Empty;

    /// <summary>Équipe du club visiteur.</summary>
    public string AwayTeamName { get; set; } = string.Empty;

    public DateTimeOffset KickoffAt { get; set; }

    public string Stadium { get; set; } = string.Empty;

    public MatchStatus Status { get; set; } = MatchStatus.Scheduled;

    /// <summary>Score domicile ; null tant que le match n'a pas commencé.</summary>
    public int? HomeScore { get; set; }

    /// <summary>Score extérieur ; null tant que le match n'a pas commencé.</summary>
    public int? AwayScore { get; set; }

    /// <summary>Formation domicile, ex. "4-3-3".</summary>
    public string HomeFormation { get; set; } = string.Empty;

    /// <summary>Formation extérieure, ex. "4-4-2".</summary>
    public string AwayFormation { get; set; } = string.Empty;

    public string Notes { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Guid GetClubId(TeamSide side) =>
        side == TeamSide.Home ? HomeClubId : AwayClubId;

    public int? GetScore(TeamSide side) =>
        side == TeamSide.Home ? HomeScore : AwayScore;
}
