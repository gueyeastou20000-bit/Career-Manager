namespace Carreer_manager.Enums;

public enum UserRole
{
    Scout = 0,
    VideoAnalyst = 1,
    Manager = 2,
    Player = 3,
    DataModerator = 4,
    SystemAdmin = 5,
    // Rôles de navigation uniquement : jamais écrits dans la colonne Users.Role (voir UserRepository).
    Analyst = 6,
    Admin = 7
}
