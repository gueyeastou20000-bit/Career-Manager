namespace Carreer_manager.Services.AI.Admin.Identity;

/// <summary>
/// Rôles canoniques définis par le module d'authentification M3 (Carreer_manager.Domain.Enums.UserRole).
/// </summary>
public enum M3CanonicalRole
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

public enum M3AccountStatus
{
    PendingValidation = 0,
    Active = 1,
    Suspended = 2
}

public enum M3IdentityStatusCode
{
    Unauthenticated = 0,
    Authenticated = 1,
    SessionExpired = 2,
    SessionRevoked = 3,
    AccountNotFound = 4,
    AccountPendingValidation = 5,
    AccountSuspended = 6
}

/// <summary>
/// Constantes de permissions M3 observées dans IdentityAccessService.ResolvePermissions,
/// ainsi que le contrat proposé pour l'accès global explicite des DataModerator.
/// </summary>
public static class M3AdminPermissions
{
    public const string AiAdminUse = "ai.admin.use";
    public const string AuditRead = "audit.read";
    public const string AuditWrite = "audit.write";

    /// <summary>
    /// Permission explicite requise pour qu'un DataModerator obtienne un accès global
    /// multi-organisations. Actuellement absente de M3 : tant que M3 ne l'émet pas,
    /// un DataModerator reste strictement borné à son organisation et ses clubs autorisés.
    /// </summary>
    public const string ProposedGlobalAuditScope = "audit.global";
}

/// <summary>
/// Miroir M5 du DTO IdentityAccessContext de M3.
/// </summary>
public sealed record M3IdentityContext(
    bool IsAuthenticated,
    M3IdentityStatusCode StatusCode,
    string? StatusMessage,
    Guid? UserId,
    string? FullName,
    string? Email,
    M3CanonicalRole? Role,
    M3AccountStatus? AccountStatus,
    bool IsAccountActive,
    Guid? OrganizationId,
    Guid? LinkedPlayerId,
    bool HasGlobalScope,
    IReadOnlyList<Guid> AttachedClubIds,
    IReadOnlyList<Guid> AccessibleLeagueIds,
    IReadOnlyList<Guid> AccessibleCompetitionIds,
    IReadOnlyList<string> Permissions,
    DateTimeOffset? SessionExpiresAt = null)
{
    public bool CanAccess =>
        IsAuthenticated
        && StatusCode == M3IdentityStatusCode.Authenticated
        && IsAccountActive
        && AccountStatus == M3AccountStatus.Active;

    public bool HasPermission(string permission) =>
        CanAccess
        && !string.IsNullOrWhiteSpace(permission)
        && Permissions is not null
        && Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Vérifie uniquement l'attachement explicite du club dans <see cref="AttachedClubIds"/>.
    /// Ne confond jamais OrganizationId avec ClubId et ne démontre pas à lui seul
    /// l'appartenance du club à une organisation.
    /// </summary>
    public bool CanAccessClub(Guid clubId) =>
        CanAccess
        && clubId != Guid.Empty
        && AttachedClubIds is not null
        && AttachedClubIds.Contains(clubId);
}

/// <summary>
/// Contrat adaptateur vers M3 IIdentityAccessService.GetCurrentContextAsync(CancellationToken).
/// </summary>
public interface IM3IdentityAccessService
{
    Task<M3IdentityContext> GetCurrentContextAsync(CancellationToken ct = default);
}

public enum ClubOrganizationVerificationStatus
{
    BelongsToOrganization,
    DoesNotBelongToOrganization,
    Unverifiable
}

/// <summary>
/// Contrat permettant de vérifier qu'un club appartient réellement à une organisation donnée.
/// Tant qu'aucune implémentation M3/M4 n'est fournie, la relation reste invérifiable (fail-closed).
/// </summary>
public interface IClubOrganizationVerifier
{
    Task<ClubOrganizationVerificationStatus> VerifyClubInOrganizationAsync(
        Guid clubId,
        Guid organizationId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Implémentation fail-closed par défaut : ne retourne jamais BelongsToOrganization
/// tant qu'une relation réelle Club ↔ Organisation n'est pas disponible depuis M3/M4.
/// </summary>
public sealed class FailClosedClubOrganizationVerifier : IClubOrganizationVerifier
{
    public Task<ClubOrganizationVerificationStatus> VerifyClubInOrganizationAsync(
        Guid clubId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (clubId == Guid.Empty || organizationId == Guid.Empty)
            return Task.FromResult(ClubOrganizationVerificationStatus.DoesNotBelongToOrganization);

        return Task.FromResult(ClubOrganizationVerificationStatus.Unverifiable);
    }
}

public sealed record AdminResolvedResourceScope(
    Guid ResourceId,
    string ResourceType,
    Guid? OrganizationId,
    Guid? ClubId,
    bool IsResolved);

/// <summary>
/// Résout l'organisation et le club réels des ressources ciblées depuis une source fiable,
/// indépendamment des valeurs fournies par la requête utilisateur.
/// </summary>
public interface IAdminResourceScopeResolver
{
    Task<IReadOnlyList<AdminResolvedResourceScope>> ResolveAsync(
        string resourceType,
        IReadOnlyList<Guid> resourceIds,
        CancellationToken cancellationToken = default);
}
