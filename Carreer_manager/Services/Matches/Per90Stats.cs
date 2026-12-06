namespace Carreer_manager.Services.Matches;

/// <summary>
/// Statistiques ramenées à 90 minutes, pour comparer des joueurs au temps de jeu différent.
/// Les valeurs indisponibles (xG, distance) restent null.
/// </summary>
public sealed record Per90Stats(
    int Minutes,
    double Goals,
    double Assists,
    double Shots,
    double PassesCompleted,
    double ProgressivePasses,
    double Interceptions,
    double Tackles,
    double DuelsWon,
    double? ExpectedGoals,
    double? DistanceKm)
{
    /// <summary>
    /// Seuil en dessous duquel les valeurs par 90 minutes sont peu représentatives
    /// (un but en 10 minutes donnerait 9 buts / 90). Valeur affichée à titre indicatif.
    /// </summary>
    public const int ReliableMinutesThreshold = 270;

    public bool IsReliable => Minutes >= ReliableMinutesThreshold;

    /// <summary>Valeur ramenée à 90 minutes ; null si la valeur est inconnue, 0 sans temps de jeu.</summary>
    public static double? Normalize(double? value, int minutes)
    {
        if (value is null) return null;
        if (minutes <= 0) return 0;
        return Math.Round(value.Value * 90.0 / minutes, 2);
    }

    public static Per90Stats From(StatTotals t) => new(
        t.Minutes,
        Normalize(t.Goals, t.Minutes) ?? 0,
        Normalize(t.Assists, t.Minutes) ?? 0,
        Normalize(t.Shots, t.Minutes) ?? 0,
        Normalize(t.PassesCompleted, t.Minutes) ?? 0,
        Normalize(t.ProgressivePasses, t.Minutes) ?? 0,
        Normalize(t.Interceptions, t.Minutes) ?? 0,
        Normalize(t.Tackles, t.Minutes) ?? 0,
        Normalize(t.DuelsWon, t.Minutes) ?? 0,
        t.ExpectedGoalsMinutes > 0 ? Normalize(t.ExpectedGoals, t.ExpectedGoalsMinutes) : null,
        t.DistanceMinutes > 0 ? Normalize(t.DistanceKm, t.DistanceMinutes) : null);
}
