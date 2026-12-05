namespace Carreer_manager.Domain.Enums;

/// <summary>
/// Rôles utilisateurs de l'application.
/// Source de vérité — validée par le responsable Authentification.
/// </summary>
public enum UserRole
{
    // Acteurs sportifs
    Player = 0,
    Scout = 1,
    Manager = 2,
    Analyst = 3,

    // Acteurs back-office
    VideoAnalyst = 4,     // analyste vidéo (distinct d'Analyst)
    DataModerator = 5,    // modérateur de données
    Admin = 6,            // administrateur
    SystemAdmin = 7       // super-admin système
}