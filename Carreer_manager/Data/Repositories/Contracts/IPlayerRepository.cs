
using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface IPlayerRepository
{
    Player? GetById(Guid id);

    IReadOnlyList<Player> GetAll();

    IReadOnlyList<Player> GetByClubId(Guid clubId);

    void Add(Player player);

    void Update(Player player);

    void UpdateStatus(Guid playerId, ValidationStatus status);
}
