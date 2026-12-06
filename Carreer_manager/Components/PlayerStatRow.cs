using System.Globalization;
using Carreer_manager.Services.Matches;

namespace Carreer_manager.Components;

/// <summary>
/// Ligne d'affichage du tableau des statistiques individuelles,
/// en valeurs brutes ou ramenées à 90 minutes.
/// </summary>
public sealed class PlayerStatRow
{
    public PlayerStatRow(PlayerMatchStatLine line, bool per90)
    {
        var p = line.Performance;
        var n = line.Per90;
        Id = p.Id;
        Name = (p.IsStarter ? "" : "↑ ") + line.PlayerName;
        Position = string.IsNullOrEmpty(p.Position) ? "—" : p.Position;
        Number = p.ShirtNumber?.ToString(CultureInfo.CurrentCulture) ?? "";
        Minutes = $"{p.MinutesPlayed}'";

        if (per90)
        {
            Goals = F(n.Goals);
            Assists = F(n.Assists);
            Shots = F(n.Shots);
            Passes = F(n.PassesCompleted);
            Progressive = F(n.ProgressivePasses);
            Interceptions = F(n.Interceptions);
            Tackles = F(n.Tackles);
            Duels = F(n.DuelsWon);
            Distance = n.DistanceKm.HasValue ? F(n.DistanceKm.Value) : "—";
            ExpectedGoals = n.ExpectedGoals.HasValue ? F(n.ExpectedGoals.Value) : "—";
        }
        else
        {
            Goals = p.Goals.ToString(CultureInfo.CurrentCulture);
            Assists = p.Assists.ToString(CultureInfo.CurrentCulture);
            Shots = $"{p.Shots} ({p.ShotsOnTarget})";
            Passes = p.PassAccuracyPct.HasValue ? $"{p.PassesCompleted}/{p.PassesAttempted} · {p.PassAccuracyPct:0}%" : $"{p.PassesCompleted}/{p.PassesAttempted}";
            Progressive = p.ProgressivePasses.ToString(CultureInfo.CurrentCulture);
            Interceptions = p.Interceptions.ToString(CultureInfo.CurrentCulture);
            Tackles = p.Tackles.ToString(CultureInfo.CurrentCulture);
            Duels = $"{p.DuelsWon}/{p.DuelsTotal}";
            Distance = p.DistanceKm.HasValue ? $"{p.DistanceKm:0.0} km" : "—";
            ExpectedGoals = p.ExpectedGoals.HasValue ? F(p.ExpectedGoals.Value) : "—";
        }
    }

    public Guid Id { get; }
    public string Name { get; }
    public string Position { get; }
    public string Number { get; }
    public string Minutes { get; }
    public string Goals { get; }
    public string Assists { get; }
    public string Shots { get; }
    public string Passes { get; }
    public string Progressive { get; }
    public string Interceptions { get; }
    public string Tackles { get; }
    public string Duels { get; }
    public string Distance { get; }
    public string ExpectedGoals { get; }

    private static string F(double value) => value.ToString("0.00", CultureInfo.CurrentCulture);
}
