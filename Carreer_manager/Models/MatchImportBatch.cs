namespace Carreer_manager.Models;

/// <summary>
/// Données validées d'un match à écrire lors d'un import.
/// <see cref="NewMatch"/> est null quand les données complètent un match existant.
/// </summary>
public sealed class MatchImportBatch
{
    public Guid MatchId { get; init; }

    public Match? NewMatch { get; init; }

    public List<MatchTeamStats> TeamStats { get; } = new();

    public List<MatchPerformance> Performances { get; } = new();

    /// <summary>Événements dans l'ordre chronologique (la séquence est attribuée à l'écriture).</summary>
    public List<MatchEvent> Events { get; } = new();
}
