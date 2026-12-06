using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Règles de cohérence des statistiques objectives (individuelles et collectives).
/// </summary>
public static class PerformanceRules
{
    public const int MaxMinutes = 130;
    public const double MaxDistanceKm = 20;
    public const double PossessionTolerance = 1.0;

    public static List<string> Validate(MatchPerformance p)
    {
        var errors = new List<string>();
        if (p.PlayerId == Guid.Empty) errors.Add("Le joueur est obligatoire.");
        if (!p.TeamSide.HasValue) errors.Add("L'équipe du joueur est obligatoire.");
        if (p.MinutesPlayed is < 0 or > MaxMinutes) errors.Add($"Les minutes jouées doivent être comprises entre 0 et {MaxMinutes}.");

        var counters = new (int Value, string Label)[]
        {
            (p.Goals, "Buts"), (p.Assists, "Passes décisives"), (p.Shots, "Tirs"), (p.ShotsOnTarget, "Tirs cadrés"),
            (p.PassesCompleted, "Passes réussies"), (p.PassesAttempted, "Passes tentées"),
            (p.ProgressivePasses, "Passes progressives"), (p.Interceptions, "Interceptions"),
            (p.Tackles, "Tacles"), (p.DuelsWon, "Duels gagnés"), (p.DuelsTotal, "Duels disputés")
        };
        foreach (var (value, label) in counters.Where(c => c.Value < 0))
            errors.Add($"{label} : valeur négative interdite.");

        if (p.ShotsOnTarget > p.Shots) errors.Add("Les tirs cadrés ne peuvent pas dépasser les tirs.");
        if (p.PassesCompleted > p.PassesAttempted) errors.Add("Les passes réussies ne peuvent pas dépasser les passes tentées.");
        if (p.ProgressivePasses > p.PassesAttempted && p.PassesAttempted > 0)
            errors.Add("Les passes progressives ne peuvent pas dépasser les passes tentées.");
        if (p.DuelsWon > p.DuelsTotal) errors.Add("Les duels gagnés ne peuvent pas dépasser les duels disputés.");
        if (p.MinutesPlayed == 0 && (p.Goals + p.Assists + p.Shots + p.PassesAttempted + p.Tackles + p.Interceptions + p.DuelsTotal) > 0)
            errors.Add("Un joueur sans temps de jeu ne peut pas avoir de statistiques.");
        if (p.ExpectedGoals is < 0 or > 10) errors.Add("Les xG doivent être compris entre 0 et 10.");
        if (p.DistanceKm is < 0 or > MaxDistanceKm) errors.Add($"La distance doit être comprise entre 0 et {MaxDistanceKm} km.");
        if (p.FormationX is < 0 or > 100 || p.FormationY is < 0 or > 100)
            errors.Add("La position dans la formation doit être comprise entre 0 et 100.");
        if (p.ShirtNumber is < 1 or > 99) errors.Add("Le numéro de maillot doit être compris entre 1 et 99.");
        if (p.Position.Length > 10) errors.Add("Le poste doit être une abréviation (10 caractères maximum).");
        return errors;
    }

    public static List<string> Validate(MatchTeamStats s, MatchTeamStats? opponent)
    {
        var errors = new List<string>();
        if (!Enum.IsDefined(s.Side)) errors.Add("Côté de l'équipe inconnu.");
        if (s.PossessionPct is < 0 or > 100) errors.Add("La possession doit être comprise entre 0 et 100 %.");

        foreach (var (value, label) in new (int? Value, string Label)[]
        {
            (s.Shots, "Tirs"), (s.ShotsOnTarget, "Tirs cadrés"), (s.Corners, "Corners"), (s.Fouls, "Fautes"),
            (s.PassesCompleted, "Passes réussies"), (s.PassesAttempted, "Passes tentées"), (s.DuelsWon, "Duels remportés")
        })
        {
            if (value < 0) errors.Add($"{label} : valeur négative interdite.");
        }

        if (s.ShotsOnTarget > s.Shots) errors.Add("Les tirs cadrés ne peuvent pas dépasser les tirs.");
        if (s.PassesCompleted > s.PassesAttempted) errors.Add("Les passes réussies ne peuvent pas dépasser les passes tentées.");

        if (opponent?.PossessionPct is { } other && s.PossessionPct is { } own &&
            Math.Abs(own + other - 100) > PossessionTolerance)
            errors.Add($"La possession des deux équipes doit totaliser 100 % (actuellement {own + other} %).");

        return errors;
    }
}
