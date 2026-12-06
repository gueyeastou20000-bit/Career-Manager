using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface IPlayerSeasonStatRepository
{
    /// <summary>
    /// Lecture bornée des statistiques saisonnières d'un joueur.
    /// </summary>
    IReadOnlyList<PlayerSeasonStat> GetByPlayerIdBounded(Guid playerId, int limit = 10);
}
