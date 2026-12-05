using Carreer_manager.Enums;

namespace Carreer_manager.Services.Navigation;

public static class NavigationCatalog
{
    private static readonly UserRole[] StaffRoles =
    [
        UserRole.Scout,
        UserRole.VideoAnalyst,
        UserRole.Manager,
        UserRole.DataModerator,
        UserRole.SystemAdmin
    ];

    private static readonly UserRole[] AdminRoles =
    [
        UserRole.DataModerator,
        UserRole.SystemAdmin
    ];

    private static readonly UserRole[] AllRoles =
    [
        UserRole.Scout,
        UserRole.VideoAnalyst,
        UserRole.Manager,
        UserRole.Player,
        UserRole.DataModerator,
        UserRole.SystemAdmin
    ];

    public static IReadOnlyList<AppRoute> AllRoutes { get; } =
    [
        new("Home", "Accueil", "\uE80F", "General", AllRoles),

        // Espace Scouting & Analyse
        new("Players", "Joueurs & Stats", "\uE716", "Scouting", StaffRoles),
        new("PitchMap", "Analyse Terrain", "\uE707", "Scouting", StaffRoles),
        new("Reports", "Rapports Scouts", "\uE8A5", "Scouting", StaffRoles),
        new("ScoutAssistant", "Assistant Scout IA", "\uE99A", "Scouting", StaffRoles),

        // Espace Joueur
        new("MyProfile", "Mon Profil Joueur", "\uE77B", "PlayerPortal", [UserRole.Player]),
        new("MyStats", "Mes Stats & Matchs", "\uE9D9", "PlayerPortal", [UserRole.Player]),

        // Espace Gestion / Back-Office
        new("AuditTickets", "Contrôle Qualité (QA)", "\uE7BA", "Admin", AdminRoles),
        new("UsersRoles", "Utilisateurs & Rôles", "\uE716", "Admin", AdminRoles),
        new("AdminAssistant", "Assistant Gestion IA", "\uE90F", "Admin", AdminRoles),

        // Paramètres
        new("Settings", "Paramètres", "\uE713", "General", AllRoles)
    ];

    public static IReadOnlyList<AppRoute> GetRoutesForRole(UserRole role)
        => AllRoutes.Where(r => r.IsAccessibleTo(role)).ToList();
}
