using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

public interface ISettingsRepository
{
    /// <summary>Retourne les paramètres de l'utilisateur, ou les valeurs par défaut s'il n'en a pas.</summary>
    UserSettings Get(Guid userId);

    void Save(UserSettings settings);

    /// <summary>Remet les valeurs par défaut et les retourne.</summary>
    UserSettings Reset(Guid userId);
}