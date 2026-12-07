using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Cumul de statistiques objectives sur un ou plusieurs matchs.
/// xG et distance ne sont cumulés que sur les matchs où la donnée existe ;
/// leurs minutes de référence sont suivies séparément pour un calcul /90 juste.
/// </summary>
public sealed record StatTotals
{
    public int Matches { get; init; }
    public int Starts { get; init; }
    public int Minutes { get; init; }
    public int Goals { get; init; }
    public int Assists { get; init; }
    public int Shots { get; init; }
    public int ShotsOnTarget { get; init; }
    public int PassesCompleted { get; init; }
    public int PassesAttempted { get; init; }
    public int ProgressivePasses { get; init; }
    public int Interceptions { get; init; }
    public int Tackles { get; init; }
    public int DuelsWon { get; init; }
    public int DuelsTotal { get; init; }
    public double? ExpectedGoals { get; init; }
    public int ExpectedGoalsMinutes { get; init; }
    public double? DistanceKm { get; init; }
    public int DistanceMinutes { get; init; }

    public double? PassAccuracyPct =>
        PassesAttempted > 0 ? Math.Round(100.0 * PassesCompleted / PassesAttempted, 1) : null;

    public double? DuelSuccessPct =>
        DuelsTotal > 0 ? Math.Round(100.0 * DuelsWon / DuelsTotal, 1) : null;

    public Per90Stats Per90 => Per90Stats.From(this);

    public static StatTotals From(IEnumerable<MatchPerformance> performances)
    {
        var list = performances.ToList();
        var withXg = list.Where(p => p.ExpectedGoals.HasValue).ToList();
        var withDistance = list.Where(p => p.DistanceKm.HasValue).ToList();

        return new StatTotals
        {
            Matches = list.Count(p => p.MinutesPlayed > 0),
            Starts = list.Count(p => p.IsStarter),
            Minutes = list.Sum(p => p.MinutesPlayed),
            Goals = list.Sum(p => p.Goals),
            Assists = list.Sum(p => p.Assists),
            Shots = list.Sum(p => p.Shots),
            ShotsOnTarget = list.Sum(p => p.ShotsOnTarget),
            PassesCompleted = list.Sum(p => p.PassesCompleted),
            PassesAttempted = list.Sum(p => p.PassesAttempted),
            ProgressivePasses = list.Sum(p => p.ProgressivePasses),
            Interceptions = list.Sum(p => p.Interceptions),
            Tackles = list.Sum(p => p.Tackles),
            DuelsWon = list.Sum(p => p.DuelsWon),
            DuelsTotal = list.Sum(p => p.DuelsTotal),
            ExpectedGoals = withXg.Count == 0 ? null : Math.Round(withXg.Sum(p => p.ExpectedGoals!.Value), 2),
            ExpectedGoalsMinutes = withXg.Sum(p => p.MinutesPlayed),
            DistanceKm = withDistance.Count == 0 ? null : Math.Round(withDistance.Sum(p => p.DistanceKm!.Value), 2),
            DistanceMinutes = withDistance.Sum(p => p.MinutesPlayed)
        };
    }
}
