
using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface IScoutingReportRepository
{
    ScoutingReport? GetById(Guid id);

    IReadOnlyList<ScoutingReport> GetByPlayerId(Guid playerId);

    /// <summary>
    /// Lecture bornée des rapports d'un joueur, du plus récent au plus ancien.
    /// </summary>
    IReadOnlyList<ScoutingReport> GetByPlayerIdBounded(Guid playerId, int limit = 20);

    void Add(ScoutingReport report);
}
