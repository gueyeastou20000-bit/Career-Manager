using Carreer_manager.Enums;
using Carreer_manager.Services.AI.Admin.Identity;

namespace Carreer_manager.Services.AI.Authorization;

/// <summary>
/// Trusted identity snapshot supplied by an adapter to the shared authentication system.
/// Values supplied directly by a UI or request context are not an identity source.
/// </summary>
public sealed record UserIdentity(
    Guid UserId,
    bool IsAuthenticated,
    bool IsActive,
    UserRole Role,
    Guid? OrganizationId = null,
    Guid? PlayerId = null,
    M3CanonicalRole? CanonicalRole = null,
    bool IsAccountActive = true,
    Guid? LinkedPlayerId = null,
    IReadOnlyList<string>? Permissions = null,
    bool HasGlobalScope = false,
    IReadOnlyList<Guid>? AttachedClubIds = null,
    IReadOnlyList<Guid>? AccessibleLeagueIds = null,
    IReadOnlyList<Guid>? AccessibleCompetitionIds = null);

/// <summary>Resolves the identity for the current execution from a trusted authentication adapter.</summary>
public interface ICurrentIdentityProvider
{
    Task<UserIdentity?> GetCurrentIdentityAsync(CancellationToken cancellationToken = default);
}

public enum AiPermission
{
    UseScoutAssistant,
    SearchPlayers,
    ComparePlayers,
    ReadScoutingReportSummaries,
    UseAdminAssistant,
    DetectDataAnomalies,
    ProposeDuplicateMerges,
    ReadAuditLogSummaries,
    UseManagerAssistant
}

/// <summary>Optional target scope. Supplying it does not imply that ownership checks exist.</summary>
public sealed record AiResourceDescriptor(
    Guid? OrganizationId = null,
    Guid? ClubId = null,
    Guid? PlayerId = null,
    string? ResourceType = null,
    Guid? ResourceId = null);

public enum AuthorizationDenialReason
{
    None,
    IdentityUnavailable,
    NotAuthenticated,
    UserInactive,
    InvalidIdentity,
    UnknownPermission,
    PermissionNotGranted
}

public sealed record AuthorizationDecision(bool IsAllowed, AuthorizationDenialReason DenialReason)
{
    public static AuthorizationDecision Allow { get; } = new(true, AuthorizationDenialReason.None);
    public static AuthorizationDecision Deny(AuthorizationDenialReason reason) => new(false, reason);
}

/// <summary>
/// Central capability authorization. Deliberately does not trust AssistantContext.RequesterRole
/// and currently makes no organization, club, or resource-ownership guarantees.
/// </summary>
public sealed class AiAuthorizationService(ICurrentIdentityProvider identityProvider)
{
    private readonly ICurrentIdentityProvider _identityProvider =
        identityProvider ?? throw new ArgumentNullException(nameof(identityProvider));

    public async Task<AuthorizationDecision> AuthorizeAsync(
        AiPermission permission,
        AiResourceDescriptor? resource = null,
        CancellationToken cancellationToken = default)
    {
        // Reserve the parameter as part of the extensible contract; no data model currently
        // supports enforcing organization/club/resource boundaries.
        _ = resource;
        if (!Enum.IsDefined(permission))
            return AuthorizationDecision.Deny(AuthorizationDenialReason.UnknownPermission);

        UserIdentity? identity = await _identityProvider
            .GetCurrentIdentityAsync(cancellationToken)
            .ConfigureAwait(false);

        return AuthorizeIdentity(identity, permission);
    }

    /// <summary>Evaluates an already-resolved trusted identity snapshot without resolving it again.</summary>
    public AuthorizationDecision AuthorizeIdentity(UserIdentity? identity, AiPermission permission)
    {
        if (!Enum.IsDefined(permission))
            return AuthorizationDecision.Deny(AuthorizationDenialReason.UnknownPermission);
        if (identity is null)
            return AuthorizationDecision.Deny(AuthorizationDenialReason.IdentityUnavailable);
        if (!identity.IsAuthenticated)
            return AuthorizationDecision.Deny(AuthorizationDenialReason.NotAuthenticated);
        if (!identity.IsActive)
            return AuthorizationDecision.Deny(AuthorizationDenialReason.UserInactive);
        if (identity.UserId == Guid.Empty || !identity.IsAccountActive)
            return AuthorizationDecision.Deny(AuthorizationDenialReason.InvalidIdentity);

        bool isScoutPermission = permission is AiPermission.UseScoutAssistant
            or AiPermission.SearchPlayers
            or AiPermission.ComparePlayers
            or AiPermission.ReadScoutingReportSummaries;
        bool isAdminPermission = permission is AiPermission.UseAdminAssistant
            or AiPermission.DetectDataAnomalies
            or AiPermission.ProposeDuplicateMerges
            or AiPermission.ReadAuditLogSummaries;

        bool allowed;
        if (identity.CanonicalRole is { } canonicalRole)
        {
            if (!Enum.IsDefined(canonicalRole))
                return AuthorizationDecision.Deny(AuthorizationDenialReason.InvalidIdentity);

            allowed = (isScoutPermission && canonicalRole == M3CanonicalRole.Scout)
                || (isAdminPermission && canonicalRole is M3CanonicalRole.DataModerator or M3CanonicalRole.Admin or M3CanonicalRole.SystemAdmin)
                || (permission == AiPermission.UseManagerAssistant && canonicalRole == M3CanonicalRole.Manager);
        }
        else
        {
            if (!Enum.IsDefined(identity.Role))
                return AuthorizationDecision.Deny(AuthorizationDenialReason.InvalidIdentity);
            allowed = (isScoutPermission && identity.Role == UserRole.Scout)
                || (isAdminPermission && identity.Role is UserRole.DataModerator or UserRole.SystemAdmin)
                || (permission == AiPermission.UseManagerAssistant && identity.Role == UserRole.Manager);
        }

        return allowed
            ? AuthorizationDecision.Allow
            : AuthorizationDecision.Deny(AuthorizationDenialReason.PermissionNotGranted);
    }
}
