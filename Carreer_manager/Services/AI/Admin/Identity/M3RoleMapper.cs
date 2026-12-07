using Carreer_manager.Enums;

namespace Carreer_manager.Services.AI.Admin.Identity;

/// <summary>
/// Mapping explicite et centralisé entre l'énumération canonique M3 (<see cref="M3CanonicalRole"/>)
/// et l'énumération historique (<see cref="UserRole"/>).
/// Tout cast numérique est interdit : Player (0 dans M3) ne peut jamais devenir Scout (0 dans l'ancien enum).
/// </summary>
public static class M3RoleMapper
{
    public static bool TryMapToLegacyRole(M3CanonicalRole canonicalRole, out UserRole legacyRole)
    {
        if (!Enum.IsDefined(canonicalRole))
        {
            legacyRole = default;
            return false;
        }

        switch (canonicalRole)
        {
            case M3CanonicalRole.Player:
                legacyRole = UserRole.Player;
                return true;
            case M3CanonicalRole.Scout:
                legacyRole = UserRole.Scout;
                return true;
            case M3CanonicalRole.Manager:
                legacyRole = UserRole.Manager;
                return true;
            case M3CanonicalRole.VideoAnalyst:
                legacyRole = UserRole.VideoAnalyst;
                return true;
            case M3CanonicalRole.DataModerator:
                legacyRole = UserRole.DataModerator;
                return true;
            case M3CanonicalRole.SystemAdmin:
                legacyRole = UserRole.SystemAdmin;
                return true;
            case M3CanonicalRole.Analyst:
            case M3CanonicalRole.Admin:
            default:
                // Analyst et Admin n'ont pas d'équivalent exact dans Carreer_manager.Enums.UserRole.
                // Ne jamais rabattre Admin sur DataModerator afin d'éviter toute confusion de privilèges.
                legacyRole = default;
                return false;
        }
    }

    public static bool TryMapFromLegacyRole(UserRole legacyRole, out M3CanonicalRole canonicalRole)
    {
        if (!Enum.IsDefined(legacyRole))
        {
            canonicalRole = default;
            return false;
        }

        switch (legacyRole)
        {
            case UserRole.Scout:
                canonicalRole = M3CanonicalRole.Scout;
                return true;
            case UserRole.VideoAnalyst:
                canonicalRole = M3CanonicalRole.VideoAnalyst;
                return true;
            case UserRole.Manager:
                canonicalRole = M3CanonicalRole.Manager;
                return true;
            case UserRole.Player:
                canonicalRole = M3CanonicalRole.Player;
                return true;
            case UserRole.DataModerator:
                canonicalRole = M3CanonicalRole.DataModerator;
                return true;
            case UserRole.SystemAdmin:
                canonicalRole = M3CanonicalRole.SystemAdmin;
                return true;
            default:
                canonicalRole = default;
                return false;
        }
    }
}
