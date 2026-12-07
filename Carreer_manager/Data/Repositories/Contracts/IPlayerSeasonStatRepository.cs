using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

/// <summary>
/// Accès aux statistiques agrégées par joueur, saison et compétition.
/// </summary>
public interface IPlayerSeasonStatRepository
{
    IReadOnlyList<PlayerSeasonStat> GetByPlayerId(Guid playerId);

    PlayerSeasonStat? Get(Guid playerId, string season, string competition);

    /// <summary>Crée ou remplace la ligne (unicité joueur + saison + compétition).</summary>
    void Upsert(PlayerSeasonStat stat);

    /// <summary>
    /// Lecture bornée des statistiques saisonnières, utilisée par le contexte Scout AI.
    /// </summary>
    IReadOnlyList<PlayerSeasonStat> GetByPlayerIdBounded(Guid playerId, int limit = 10);
}
