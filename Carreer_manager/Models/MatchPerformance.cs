using Carreer_manager.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Participation d'un joueur à un match et ses statistiques objectives.
/// Les évaluations subjectives sont stockées à part (<see cref="PlayerMatchRating"/>).
/// </summary>
public sealed class MatchPerformance
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }

    /// <summary>
    /// Match de rattachement. Null uniquement pour les performances historiques
    /// enregistrées avant l'introduction de la table Matches.
    /// </summary>
    public Guid? MatchId { get; set; }

    public DateOnly MatchDate { get; set; }
    public string Opponent { get; set; } = string.Empty;

    // --- Composition ---
    public TeamSide? TeamSide { get; set; }
    public bool IsStarter { get; set; }
    public string Position { get; set; } = string.Empty;
    public int? ShirtNumber { get; set; }

    /// <summary>Position dans la formation (0 à 100, axe du jeu de gauche à droite).</summary>
    public double? FormationX { get; set; }

    /// <summary>Position dans la formation (0 à 100, largeur du terrain).</summary>
    public double? FormationY { get; set; }

    // --- Statistiques objectives ---
    public int MinutesPlayed { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int Shots { get; set; }
    public int ShotsOnTarget { get; set; }
    public int PassesCompleted { get; set; }
    public int PassesAttempted { get; set; }
    public int ProgressivePasses { get; set; }
    public int Interceptions { get; set; }
    public int Tackles { get; set; }
    public int DuelsWon { get; set; }
    public int DuelsTotal { get; set; }

    /// <summary>Expected Goals ; null si la donnée n'est pas disponible.</summary>
    public double? ExpectedGoals { get; set; }

    /// <summary>Distance parcourue en km ; null si la donnée n'est pas disponible.</summary>
    public double? DistanceKm { get; set; }

    public double? PassAccuracyPct =>
        PassesAttempted > 0
            ? Math.Round(100.0 * PassesCompleted / PassesAttempted, 1)
            : null;

    public IReadOnlyDictionary<string, double> GetPer90Stats()
    {
        if (MinutesPlayed <= 0)
        {
            return new Dictionary<string, double>
            {
                ["GoalsPer90"] = 0,
                ["AssistsPer90"] = 0,
                ["ProgressivePassesPer90"] = 0,
                ["ExpectedGoalsPer90"] = 0
            };
        }

        double factor = 90.0 / MinutesPlayed;
        return new Dictionary<string, double>
        {
            ["GoalsPer90"] = Math.Round(Goals * factor, 2),
            ["AssistsPer90"] = Math.Round(Assists * factor, 2),
            ["ProgressivePassesPer90"] = Math.Round(ProgressivePasses * factor, 2),
            ["ExpectedGoalsPer90"] = Math.Round((ExpectedGoals ?? 0) * factor, 2)
        };
    }
}
