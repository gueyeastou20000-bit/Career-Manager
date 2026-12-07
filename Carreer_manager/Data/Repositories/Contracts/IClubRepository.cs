using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface IClubRepository
{
    IReadOnlyList<Club> GetAll();
    IReadOnlyList<Club> GetByLeagueId(Guid leagueId);
    Club? GetById(Guid id);
    Club? FindByName(string name, SqliteTransaction? transaction = null);
    void Add(Club club, SqliteTransaction? transaction = null);
    void Update(Club club);
}
