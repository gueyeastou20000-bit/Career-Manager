using Carreer_manager.Enums;

namespace Carreer_manager.Services.Navigation;

public static class NavigationCatalog
{
    private static readonly UserRole[] StaffRoles = new UserRole[]
    {
        UserRole.Scout,
        UserRole.VideoAnalyst,
        UserRole.Manager,
        UserRole.Analyst,
        UserRole.DataModerator,
        UserRole.Admin,
        UserRole.SystemAdmin
    };

    private static readonly UserRole[] AdminRoles = new UserRole[]
    {
        UserRole.DataModerator,
        UserRole.Admin,
        UserRole.SystemAdmin
    };

    private static readonly UserRole[] PlayerDirectoryRoles = new UserRole[]
    {
        UserRole.Manager,
        UserRole.Player
    };

    private static readonly UserRole[] AllRoles = new UserRole[]
    {
        UserRole.Scout,
        UserRole.VideoAnalyst,
        UserRole.Manager,
        UserRole.Player,
        UserRole.Analyst,
        UserRole.DataModerator,
        UserRole.Admin,
        UserRole.SystemAdmin
    };

    public static IReadOnlyList<AppRoute> AllRoutes { get; } = new AppRoute[]
    {
        new("Home", "Accueil", "\uE80F", "General", AllRoles),

        // Espace Scouting & Analyse
        new("Players", "Joueurs & Stats", "\uE716", "Scouting", PlayerDirectoryRoles),
        new("Matches", "Matchs", "\uE787", "Scouting", StaffRoles),
        new("PerformanceHistory", "Historique & \u00C9volution", "\uE9D2", "Scouting", StaffRoles),
        new("PitchMap", "Analyse Terrain", "\uE707", "Scouting", StaffRoles),
        new("CompetitionAnalysis", "Analyse Comp\u00E9tition", "\uE9F9", "Scouting", AllRoles),
        new("Videos", "Vid\u00E9oth\u00E8que Joueurs", "\uE714", "Scouting", StaffRoles),
        new("Reports", "Rapports Scouts", "\uE8A5", "Scouting", new UserRole[] { UserRole.Scout, UserRole.Manager }),
        new("ScoutAssistant", "Centre d'analyse IA", "\uE945", "Scouting", StaffRoles),
        new("ManagerAssistant", "Analyse IA Manager", "\uE99A", "Scouting", new UserRole[] { UserRole.Manager }),

        // Espace Joueur
        new("MyProfile", "Mon Profil Joueur", "\uE77B", "PlayerPortal", new UserRole[] { UserRole.Player }),
        new("MyStats", "Mes Stats & Matchs", "\uE9D9", "PlayerPortal", new UserRole[] { UserRole.Player }),
        new("MyContent", "Publier Vid\u00E9os & Matchs", "\uE898", "PlayerPortal", new UserRole[] { UserRole.Player }),

        // Espace Gestion / Back-Office
        new("Moderation", "Validation des Contenus", "", "Admin", AdminRoles),
        new("AuditTickets", "Contrôle Qualité (QA)", "\uE7BA", "Admin", AdminRoles),
        new("UsersRoles", "Utilisateurs & Rôles", "\uE716", "Admin", AdminRoles),

        // Paramètres
        new("Settings", "Paramètres", "\uE713", "General", AllRoles)
    };

    public static IReadOnlyList<AppRoute> GetRoutesForRole(UserRole role)
        => AllRoutes.Where(r => r.IsAccessibleTo(role)).ToArray();
}
