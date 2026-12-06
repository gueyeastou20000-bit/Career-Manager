using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>Indicateur suivi dans une courbe d'évolution.</summary>
public enum PerformanceMetric
{
    /// <summary>Note globale moyenne (évaluation subjective).</summary>
    Rating = 0,
    Minutes = 1,
    Goals = 2,
    Assists = 3,
    Shots = 4,
    ExpectedGoals = 5,
    PassAccuracy = 6,
    DuelSuccess = 7,
    DefensiveActions = 8,
    DistanceKm = 9
}

/// <summary>
/// Une ligne de l'historique match par match d'un joueur.
/// Les statistiques objectives (<see cref="Performance"/>) et l'évaluation subjective
/// (<see cref="AverageRating"/>) restent deux informations distinctes.
/// </summary>
public sealed record PerformanceHistoryEntry(
    MatchPerformance Performance,
    Guid? MatchId,
    DateOnly Date,
    string Season,
    string CompetitionName,
    string OpponentName,
    TeamSide? Side,
    string Result,
    double? AverageRating,
    int RatingCount)
{
    public string DateLabel => Date.ToString("dd/MM/yyyy");

    public string SeasonLabel => string.IsNullOrEmpty(Season) ? "—" : Season;

    public string VenueLabel => Side switch
    {
        TeamSide.Home => "Dom.",
        TeamSide.Away => "Ext.",
        _ => "—"
    };

    public string RatingLabel => AverageRating?.ToString("0.0") ?? "—";

    public string StatsLabel =>
        $"{Performance.MinutesPlayed}' · {Performance.Goals} B · {Performance.Assists} PD · {Performance.Shots} tirs" +
        (Performance.PassAccuracyPct is { } pct ? $" · passes {pct:0}%" : string.Empty) +
        (Performance.ExpectedGoals is { } xg ? $" · xG {xg:0.00}" : string.Empty);
}

/// <summary>Historique d'un joueur sur une saison ou sur toute sa carrière enregistrée.</summary>
public sealed record PlayerPerformanceHistory(
    Guid PlayerId,
    string PlayerName,
    string? Season,
    IReadOnlyList<PerformanceHistoryEntry> Entries,
    StatTotals Totals,
    double? AverageRating,
    int RatedMatches);

/// <summary>Synthèse d'une saison (toutes compétitions confondues).</summary>
public sealed record PlayerSeasonSummary(
    string Season,
    IReadOnlyList<string> Competitions,
    StatTotals Totals,
    double? AverageRating,
    int RatedMatches)
{
    public string CompetitionsLabel => Competitions.Count == 0 ? "—" : string.Join(", ", Competitions);

    public string RatingLabel => AverageRating?.ToString("0.0") ?? "—";
}

/// <summary>Point d'une courbe d'évolution (valeur null = donnée indisponible pour ce match).</summary>
public sealed record PerformancePoint(DateOnly Date, string Label, double? Value, double? MovingAverage);

/// <summary>Série chronologique d'un indicateur pour un joueur.</summary>
public sealed record PerformanceSeries(
    Guid PlayerId,
    PerformanceMetric Metric,
    string MetricLabel,
    IReadOnlyList<PerformancePoint> Points)
{
    /// <summary>Nombre de matchs pris en compte pour la moyenne mobile.</summary>
    public const int MovingAverageWindow = 3;

    public double? Average
    {
        get
        {
            var values = Points.Where(p => p.Value.HasValue).Select(p => p.Value!.Value).ToList();
            return values.Count == 0 ? null : Math.Round(values.Average(), 2);
        }
    }
}

/// <summary>
/// Ligne de comparaison entre joueurs : totaux, valeurs par 90 minutes et note moyenne.
/// Prévue pour être consommée par d'autres modules (comparateur, rapports).
/// </summary>
public sealed record PlayerComparisonRow(
    Guid PlayerId,
    string PlayerName,
    string Position,
    StatTotals Totals,
    Per90Stats Per90,
    double? AverageRating,
    int RatedMatches)
{
    public string RatingLabel => AverageRating?.ToString("0.0") ?? "—";

    public string ReliabilityLabel => Per90.IsReliable
        ? string.Empty
        : $"Moins de {Per90Stats.ReliableMinutesThreshold} min : valeurs /90 peu représentatives";
}

public static class PerformanceMetricLabels
{
    public static string Label(PerformanceMetric metric) => metric switch
    {
        PerformanceMetric.Rating => "Note moyenne (évaluations)",
        PerformanceMetric.Minutes => "Minutes jouées",
        PerformanceMetric.Goals => "Buts",
        PerformanceMetric.Assists => "Passes décisives",
        PerformanceMetric.Shots => "Tirs",
        PerformanceMetric.ExpectedGoals => "xG",
        PerformanceMetric.PassAccuracy => "Précision des passes (%)",
        PerformanceMetric.DuelSuccess => "Duels gagnés (%)",
        PerformanceMetric.DefensiveActions => "Tacles + interceptions",
        PerformanceMetric.DistanceKm => "Distance (km)",
        _ => metric.ToString()
    };

    /// <summary>Bornes fixes de l'axe vertical quand elles existent (note sur 10, pourcentages).</summary>
    public static (double Min, double Max)? FixedRange(PerformanceMetric metric) => metric switch
    {
        PerformanceMetric.Rating => (0, 10),
        PerformanceMetric.PassAccuracy or PerformanceMetric.DuelSuccess => (0, 100),
        PerformanceMetric.Minutes => (0, PerformanceRules.MaxMinutes),
        _ => null
    };
}
