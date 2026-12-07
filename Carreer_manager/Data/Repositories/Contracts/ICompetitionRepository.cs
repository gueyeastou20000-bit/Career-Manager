using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface ICompetitionRepository
{
    IReadOnlyList<Competition> GetAll();
    Competition? GetById(Guid id);
    Competition? FindByNameAndSeason(string name, string season, SqliteTransaction? transaction = null);
    IReadOnlyList<Guid> GetClubIds(Guid competitionId);
    void Add(Competition competition, SqliteTransaction? transaction = null);
    void Update(Competition competition);
    bool AddClub(Guid competitionId, Guid clubId, SqliteTransaction? transaction = null);
    bool RemoveClub(Guid competitionId, Guid clubId);
}
