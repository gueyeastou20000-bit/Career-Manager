namespace Carreer_manager.Domain.Enums;

/// <summary>Canonical M3 roles. Values are never cast to the legacy M4 enum.</summary>
public enum UserRole
{
    Player = 0,
    Scout = 1,
    Manager = 2,
    Analyst = 3,
    VideoAnalyst = 4,
    DataModerator = 5,
    Admin = 6,
    SystemAdmin = 7
}
