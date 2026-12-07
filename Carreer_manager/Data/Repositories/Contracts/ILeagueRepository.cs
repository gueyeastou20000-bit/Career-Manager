using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface ILeagueRepository
{
    IReadOnlyList<League> GetAll();
    League? GetById(Guid id);
    League? FindByName(string name, SqliteTransaction? transaction = null);
    void Add(League league, SqliteTransaction? transaction = null);
    void Update(League league);
}
