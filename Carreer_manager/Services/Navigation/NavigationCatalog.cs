using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Services.Navigation;

public static class NavigationCatalog
{
    private static readonly UserRole[] StaffRoles = new UserRole[]
    {
        UserRole.Scout,
        UserRole.Analyst,
        UserRole.VideoAnalyst,
        UserRole.Manager,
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

    private static readonly UserRole[] AllRoles = new UserRole[]
    {
        UserRole.Player,
        UserRole.Scout,
        UserRole.Manager,
        UserRole.Analyst,
        UserRole.VideoAnalyst,
        UserRole.DataModerator,
        UserRole.Admin,
        UserRole.SystemAdmin
    };

    public static IReadOnlyList<AppRoute> AllRoutes { get; } = new AppRoute[]
    {
        new("Home", "Accueil", "\uE80F", "General", AllRoles),
        new("Profile", "Mon Profil", "\uE77B", "Account", AllRoles),
        new("Sessions", "Sessions", "\uE72E", "Account", AllRoles),
        new("Clubs", "Clubs", "\uE821", "Competitions", AllRoles),
        new("Competitions", "Ligues & Compétitions", "\uE7C1", "Competitions", AllRoles),

        // Espace Gestion / Back-Office
        new("UsersRoles", "Comptes & Rôles", "\uE716", "Admin", AdminRoles),

        // Paramètres & À propos
        new("Settings", "Paramètres", "\uE713", "General", AllRoles),
        new("About", "À propos", "\uE946", "General", AllRoles)
    };

    public static IReadOnlyList<AppRoute> GetRoutesForRole(UserRole role)
        => AllRoutes.Where(r => r.IsAccessibleTo(role)).ToArray();
}
