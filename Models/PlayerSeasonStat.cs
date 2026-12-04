namespace Carreer_manager.Models;

public sealed class PlayerSeasonStat
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public string Season { get; set; } = string.Empty;
    public string Competition { get; set; } = string.Empty;
    public int MatchesPlayed { get; set; }
    public int MinutesPlayed { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public int ProgressivePasses { get; set; }
    public double PassCompletionRate { get; set; }
    public double ExpectedGoals { get; set; }
    public double DistanceKm { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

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
            ["ExpectedGoalsPer90"] = Math.Round(ExpectedGoals * factor, 2)
        };
    }
}
