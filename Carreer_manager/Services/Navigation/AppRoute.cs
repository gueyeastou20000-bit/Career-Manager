using Carreer_manager.Enums;

namespace Carreer_manager.Services.Navigation;

public sealed record AppRoute(
    string Key,
    string Title,
    string Glyph,
    string Section,
    IReadOnlyList<UserRole> AllowedRoles
)
{
    /// <summary>
    /// Les administrateurs ont accès à tous les modules, sauf l'espace joueur
    /// (qui suppose une fiche joueur liée au compte) et l'analyse IA d'un club de manager.
    /// </summary>
    public bool IsAccessibleTo(UserRole role) =>
        AllowedRoles.Contains(role)
        || (role is UserRole.Admin or UserRole.SystemAdmin && Section != "PlayerPortal" && Key != "ManagerAssistant");
}
