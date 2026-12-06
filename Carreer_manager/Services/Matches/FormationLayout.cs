using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Calcule les positions par défaut des titulaires à partir d'une formation ("4-3-3").
/// Repère « équipe » : X de 0 (son but) à 100 (but adverse), Y de 0 à 100 dans la largeur.
/// Une position enregistrée (FormationX/Y) est toujours prioritaire.
/// </summary>
public static class FormationLayout
{
    private const double GoalkeeperX = 6;
    private const double FirstLineX = 24;
    private const double LastLineX = 82;

    /// <summary>Positions (X, Y) par ligne pour une formation ; la gardien en premier.</summary>
    public static IReadOnlyList<(double X, double Y)> Slots(string? formation)
    {
        var lines = MatchRules.IsValidFormation(formation) && !string.IsNullOrWhiteSpace(formation)
            ? formation.Split('-').Select(int.Parse).ToArray()
            : new[] { 4, 4, 2 };

        var slots = new List<(double, double)> { (GoalkeeperX, 50) };
        for (int line = 0; line < lines.Length; line++)
        {
            double x = lines.Length == 1
                ? (FirstLineX + LastLineX) / 2
                : FirstLineX + (LastLineX - FirstLineX) * line / (lines.Length - 1);
            int count = lines[line];
            for (int i = 0; i < count; i++)
                slots.Add((x, Math.Round(100.0 * (i + 1) / (count + 1), 1)));
        }
        return slots;
    }

    /// <summary>
    /// Attribue une position à chaque titulaire : position enregistrée, sinon le prochain
    /// emplacement libre de la formation (gardien « GK » en priorité). Remplaçants exclus.
    /// </summary>
    public static IReadOnlyDictionary<Guid, (double X, double Y)> Assign(
        IEnumerable<MatchPerformance> performances, string? formation)
    {
        var starters = performances.Where(p => p.IsStarter).ToList();
        var result = new Dictionary<Guid, (double, double)>();
        var free = new Queue<(double X, double Y)>(Slots(formation));

        var ordered = starters
            .OrderByDescending(p => p.Position.Equals("GK", StringComparison.OrdinalIgnoreCase))
            .ThenBy(p => DefensiveOrder(p.Position))
            .ThenBy(p => p.ShirtNumber ?? 99);

        foreach (var p in ordered)
        {
            if (p.FormationX.HasValue && p.FormationY.HasValue)
            {
                result[p.Id] = (p.FormationX.Value, p.FormationY.Value);
                continue;
            }
            result[p.Id] = free.Count > 0 ? free.Dequeue() : (50, 50);
        }
        return result;
    }

    private static int DefensiveOrder(string position) => position.ToUpperInvariant() switch
    {
        "GK" => 0,
        "CB" or "LB" or "RB" or "LWB" or "RWB" or "DF" or "DEF" => 1,
        "DM" or "CDM" => 2,
        "CM" or "LM" or "RM" or "MF" or "MIL" => 3,
        "AM" or "CAM" => 4,
        "LW" or "RW" => 5,
        "ST" or "CF" or "FW" or "ATT" => 6,
        _ => 4
    };
}
