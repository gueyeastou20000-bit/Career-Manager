
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface IPlayerRepository
{
    Player? GetById(Guid id);

    IReadOnlyList<Player> GetAll(SqliteTransaction? transaction = null);

    /// <summary>
    /// Recherche les joueurs en combinant les critères renseignés.
    /// Le nom est recherché partiellement ; SQLite LIKE par défaut est insensible
    /// à la casse ASCII, mais ne garantit pas le repli de casse Unicode.
    /// </summary>
    IReadOnlyList<Player> Search(
        string? name = null,
        Guid? clubId = null,
        ValidationStatus? status = null);

    /// <summary>
    /// Recherche bornée de joueurs en lecture seule avec limite SQL obligatoire.
    /// </summary>
    IReadOnlyList<Player> SearchBounded(
        string? name = null,
        Guid? clubId = null,
        ValidationStatus? status = null,
        int limit = 25,
        string? primaryPosition = null,
        int offset = 0);

    IReadOnlyList<Player> GetByClubId(Guid clubId);

    void Add(Player player, SqliteTransaction? transaction = null);

    void Update(Player player);

    void UpdateStatus(Guid playerId, ValidationStatus status);
}
