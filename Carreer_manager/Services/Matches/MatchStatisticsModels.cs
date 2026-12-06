using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>Ligne de comparaison d'une statistique collective entre les deux équipes.</summary>
public sealed record TeamStatComparison(string Label, double? Home, double? Away, string Unit = "")
{
    public string HomeText => Home.HasValue ? $"{Home.Value:0.#}{Unit}" : "—";

    public string AwayText => Away.HasValue ? $"{Away.Value:0.#}{Unit}" : "—";

    /// <summary>Part domicile (0 à 1) pour les barres comparatives ; 0,5 si inconnue.</summary>
    public double HomeShare =>
        Home is { } h && Away is { } a && h + a > 0 ? h / (h + a) : 0.5;

    /// <summary>Part domicile en pourcentage (barre comparative).</summary>
    public double HomePercent => Home.HasValue || Away.HasValue ? Math.Round(HomeShare * 100, 1) : 0;

    /// <summary>Part extérieure en pourcentage (barre comparative).</summary>
    public double AwayPercent => Home.HasValue || Away.HasValue ? Math.Round((1 - HomeShare) * 100, 1) : 0;
}

/// <summary>Statistiques collectives d'un match et comparaison prête à afficher.</summary>
public sealed record MatchTeamStatistics(MatchTeamStats? Home, MatchTeamStats? Away)
{
    public bool HasData => Home is not null || Away is not null;

    public IReadOnlyList<TeamStatComparison> Rows => new[]
    {
        new TeamStatComparison("Possession", Home?.PossessionPct, Away?.PossessionPct, " %"),
        new TeamStatComparison("Tirs", Home?.Shots, Away?.Shots),
        new TeamStatComparison("Tirs cadrés", Home?.ShotsOnTarget, Away?.ShotsOnTarget),
        new TeamStatComparison("Corners", Home?.Corners, Away?.Corners),
        new TeamStatComparison("Fautes", Home?.Fouls, Away?.Fouls),
        new TeamStatComparison("Passes réussies", Home?.PassesCompleted, Away?.PassesCompleted),
        new TeamStatComparison("Précision des passes", Home?.PassAccuracyPct, Away?.PassAccuracyPct, " %"),
        new TeamStatComparison("Duels remportés", Home?.DuelsWon, Away?.DuelsWon)
    };
}

/// <summary>Performance d'un joueur dans un match, avec son nom.</summary>
public sealed record PlayerMatchStatLine(MatchPerformance Performance, string PlayerName)
{
    public TeamSide? Side => Performance.TeamSide;

    public StatTotals Totals => StatTotals.From(new[] { Performance });

    public Per90Stats Per90 => Totals.Per90;
}
