namespace Carreer_manager.Domain.Enums;

/// <summary>
/// Statut de validation d'un profil joueur.
/// ⚠️ Géré par le module admin/profils, PAS par l'authentification.
/// </summary>
public enum ValidationStatus
{
    Pending = 0,
    PendingVerification = 1,
    Validated = 2,
    Rejected = 3
}