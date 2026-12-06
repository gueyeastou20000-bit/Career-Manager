using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

/// <summary>
/// Accès aux performances individuelles objectives (une ligne par joueur et par match).
/// </summary>
public interface IMatchPerformanceRepository
{
    MatchPerformance? GetById(Guid id);

    MatchPerformance? GetByMatchAndPlayer(Guid matchId, Guid playerId);

    IReadOnlyList<MatchPerformance> GetByMatchId(Guid matchId);

    /// <summary>Performances du joueur, de la plus ancienne à la plus récente.</summary>
    IReadOnlyList<MatchPerformance> GetByPlayerId(Guid playerId);

    void Add(MatchPerformance performance);

    void Update(MatchPerformance performance);

    /// <summary>Supprime la performance et, en cascade, ses actions terrain.</summary>
    bool Delete(Guid id);
}
