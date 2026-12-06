using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

/// <summary>
/// Accès au fil chronologique des matchs.
/// Les listes sont toujours triées par (Minute, AddedTime, Sequence).
/// </summary>
public interface IMatchEventRepository
{
    MatchEvent? GetById(Guid id);

    IReadOnlyList<MatchEvent> GetByMatchId(Guid matchId);

    /// <summary>Événements où le joueur est acteur principal ou associé.</summary>
    IReadOnlyList<MatchEvent> GetByPlayerId(Guid playerId);

    /// <summary>Ajoute l'événement ; si Sequence vaut 0, la séquence suivante du match est attribuée.</summary>
    void Add(MatchEvent matchEvent);

    void Update(MatchEvent matchEvent);

    bool Delete(Guid id);
}
