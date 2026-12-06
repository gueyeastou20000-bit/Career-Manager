using Carreer_manager.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Statistiques collectives objectives d'une équipe pour un match.
/// Une valeur null signifie « donnée non disponible » (différent de 0).
/// </summary>
public sealed class MatchTeamStats
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MatchId { get; set; }

    public TeamSide Side { get; set; }

    /// <summary>Possession en pourcentage (0 à 100).</summary>
    public double? PossessionPct { get; set; }

    public int? Shots { get; set; }

    public int? ShotsOnTarget { get; set; }

    public int? Corners { get; set; }

    public int? Fouls { get; set; }

    public int? PassesCompleted { get; set; }

    public int? PassesAttempted { get; set; }

    public int? DuelsWon { get; set; }

    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Précision des passes en pourcentage, calculée.</summary>
    public double? PassAccuracyPct =>
        PassesCompleted.HasValue && PassesAttempted is > 0
            ? Math.Round(100.0 * PassesCompleted.Value / PassesAttempted.Value, 1)
            : null;
}
