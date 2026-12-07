using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface IPlayerMediaRepository
{
    IReadOnlyList<PlayerMedia> GetByPlayerId(Guid playerId);
    PlayerMedia? GetById(Guid mediaId);
    void Add(PlayerMedia media);
    bool Remove(Guid mediaId);
}
