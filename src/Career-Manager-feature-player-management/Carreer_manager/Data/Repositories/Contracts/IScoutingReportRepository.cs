
using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface IScoutingReportRepository
{
    ScoutingReport? GetById(Guid id);

    IReadOnlyList<ScoutingReport> GetByPlayerId(Guid playerId);

    void Add(ScoutingReport report);
}
