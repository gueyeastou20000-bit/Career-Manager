using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

/// <summary>
/// Accès aux actions spatiales (tirs, passes clés...) des performances.
/// </summary>
public interface IPitchEventRepository
{
    IReadOnlyList<PitchEvent> GetByMatchPerformanceId(Guid matchPerformanceId);

    /// <summary>Toutes les actions des joueurs d'un match.</summary>
    IReadOnlyList<PitchEvent> GetByMatchId(Guid matchId);

    void Add(PitchEvent pitchEvent);

    bool Delete(Guid id);
}
