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
    public bool IsAccessibleTo(UserRole role) => AllowedRoles.Contains(role);
}
