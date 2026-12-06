namespace Carreer_manager.Services.Settings;

/// <summary>
/// Fournit l'identifiant de l'utilisateur courant.
/// Sera remplacé par le service d'authentification du membre responsable de cette partie.
/// </summary>
public interface ICurrentUserService
{
    Guid CurrentUserId { get; }
}