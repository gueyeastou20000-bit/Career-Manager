using Carreer_manager.Services.AI.Admin.Identity;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;

namespace Carreer_manager.Services.AI.Admin.Authorization;

/// <summary>
/// Contrôleur de périmètre Admin AI basé sur le contexte d'identité M3 vérifié.
/// Applique la règle hybride DataModerator :
/// - Par défaut : périmètre strictement organisationnel (OrganizationId / AttachedClubIds).
/// - Accès global : uniquement avec la permission explicite <see cref="M3AdminPermissions.ProposedGlobalAuditScope"/>
///   et <see cref="M3IdentityContext.HasGlobalScope"/>.
/// </summary>
public sealed class M3AdminResourceAuthorizer : IAiContextResourceAuthorizer
{
    private readonly IM3IdentityAccessService _identityAccessService;
    private readonly IClubOrganizationVerifier? _clubOrganizationVerifier;
    private readonly IAdminResourceScopeResolver? _resourceScopeResolver;

    public M3AdminResourceAuthorizer(
        IM3IdentityAccessService identityAccessService,
        IClubOrganizationVerifier? clubOrganizationVerifier = null,
        IAdminResourceScopeResolver? resourceScopeResolver = null)
    {
        _identityAccessService = identityAccessService ?? throw new ArgumentNullException(nameof(identityAccessService));
        _clubOrganizationVerifier = clubOrganizationVerifier;
        _resourceScopeResolver = resourceScopeResolver;
    }

    public async Task<AiContextResourceDecision> CheckAsync(
        UserIdentity trustedIdentity,
        AiResourceDescriptor resource,
        IReadOnlyList<Guid> resourceIds,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (trustedIdentity is null
            || !trustedIdentity.IsAuthenticated
            || !trustedIdentity.IsActive
            || trustedIdentity.UserId == Guid.Empty)
        {
            return AiContextResourceDecision.Deny;
        }

        if (resource is null || IsEmptyDescriptor(resource) || HasEmptyGuid(resource, resourceIds))
        {
            return AiContextResourceDecision.Deny;
        }

        M3IdentityContext? context;
        try
        {
            context = await _identityAccessService
                .GetCurrentContextAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return AiContextResourceDecision.CannotVerify;
        }

        if (context is null
            || !context.CanAccess
            || context.UserId != trustedIdentity.UserId
            || context.Role is not { } role
            || role is not (M3CanonicalRole.DataModerator or M3CanonicalRole.Admin or M3CanonicalRole.SystemAdmin)
            || !context.HasPermission(M3AdminPermissions.AiAdminUse))
        {
            return AiContextResourceDecision.Deny;
        }

        if (role == M3CanonicalRole.DataModerator)
        {
            bool hasExplicitGlobalPermission = context.HasGlobalScope
                && context.HasPermission(M3AdminPermissions.ProposedGlobalAuditScope);

            if (hasExplicitGlobalPermission)
                return await CheckGlobalAccessAsync(resource, resourceIds, cancellationToken).ConfigureAwait(false);

            return await CheckScopedAccessAsync(context, resource, resourceIds, cancellationToken).ConfigureAwait(false);
        }

        // Admin / SystemAdmin : HasGlobalScope n'est jamais une permission à lui seul.
        if (context.HasGlobalScope && context.HasPermission(M3AdminPermissions.ProposedGlobalAuditScope))
            return await CheckGlobalAccessAsync(resource, resourceIds, cancellationToken).ConfigureAwait(false);

        return await CheckScopedAccessAsync(context, resource, resourceIds, cancellationToken).ConfigureAwait(false);
    }

    private async Task<AiContextResourceDecision> CheckScopedAccessAsync(
        M3IdentityContext context,
        AiResourceDescriptor resource,
        IReadOnlyList<Guid> resourceIds,
        CancellationToken cancellationToken)
    {
        if (context.OrganizationId is not { } userOrgId || userOrgId == Guid.Empty)
        {
            // Aucun périmètre organisationnel vérifiable : comportement fermé.
            return AiContextResourceDecision.Deny;
        }

        Guid[] targetResourceIds = resourceIds is { Count: > 0 }
            ? resourceIds.Where(static id => id != Guid.Empty).Distinct().ToArray()
            : resource.ResourceId is { } resourceId && resourceId != Guid.Empty
                ? [resourceId]
                : Array.Empty<Guid>();
        if (targetResourceIds.Length == 0 || _resourceScopeResolver is null)
            return AiContextResourceDecision.CannotVerify;

        IReadOnlyList<AdminResolvedResourceScope> resolved;
        try
        {
            resolved = await _resourceScopeResolver
                .ResolveAsync(resource.ResourceType!, targetResourceIds, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return AiContextResourceDecision.CannotVerify;
        }

        if (resolved is null || resolved.Count != targetResourceIds.Length
            || resolved.Any(scope => !scope.IsResolved || scope.ResourceId == Guid.Empty))
            return AiContextResourceDecision.CannotVerify;

        foreach (AdminResolvedResourceScope target in resolved)
        {
            if (target.OrganizationId != userOrgId)
                return AiContextResourceDecision.Deny;

            if (resource.OrganizationId is { } requestedOrg && target.OrganizationId != requestedOrg)
                return AiContextResourceDecision.Deny;

            if (resource.ClubId is { } requestedClub && target.ClubId != requestedClub)
                return AiContextResourceDecision.Deny;

            if (target.ClubId is not { } resolvedClub)
                continue;

            if (context.AttachedClubIds is null || !context.AttachedClubIds.Contains(resolvedClub))
                return AiContextResourceDecision.Deny;

            if (_clubOrganizationVerifier is null)
                return AiContextResourceDecision.CannotVerify;

            ClubOrganizationVerificationStatus membership = await _clubOrganizationVerifier
                .VerifyClubInOrganizationAsync(resolvedClub, userOrgId, cancellationToken)
                .ConfigureAwait(false);

            if (membership == ClubOrganizationVerificationStatus.DoesNotBelongToOrganization)
                return AiContextResourceDecision.Deny;
            if (membership != ClubOrganizationVerificationStatus.BelongsToOrganization)
                return AiContextResourceDecision.CannotVerify;
        }

        return AiContextResourceDecision.Allow;

    }

    private async Task<AiContextResourceDecision> CheckGlobalAccessAsync(
        AiResourceDescriptor resource,
        IReadOnlyList<Guid> resourceIds,
        CancellationToken cancellationToken)
    {
        if (_resourceScopeResolver is null)
            return AiContextResourceDecision.CannotVerify;

        Guid[] ids = resourceIds is { Count: > 0 }
            ? resourceIds.Where(static id => id != Guid.Empty).Distinct().ToArray()
            : resource.ResourceId is { } resourceId && resourceId != Guid.Empty
                ? [resourceId]
                : Array.Empty<Guid>();
        if (ids.Length == 0)
            return AiContextResourceDecision.CannotVerify;

        IReadOnlyList<AdminResolvedResourceScope> resolved;
        try
        {
            resolved = await _resourceScopeResolver.ResolveAsync(resource.ResourceType!, ids, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            return AiContextResourceDecision.CannotVerify;
        }

        return resolved is not null
            && resolved.Count == ids.Length
            && resolved.All(static scope => scope.IsResolved && scope.ResourceId != Guid.Empty)
            ? AiContextResourceDecision.Allow
            : AiContextResourceDecision.CannotVerify;
    }

    private static bool IsEmptyDescriptor(AiResourceDescriptor resource) =>
        resource.OrganizationId is null
        && resource.ClubId is null
        && resource.PlayerId is null
        && resource.ResourceId is null
        && string.IsNullOrWhiteSpace(resource.ResourceType)
        || string.IsNullOrWhiteSpace(resource.ResourceType);

    private static bool HasEmptyGuid(AiResourceDescriptor resource, IReadOnlyList<Guid>? resourceIds) =>
        resource.OrganizationId == Guid.Empty
        || resource.ClubId == Guid.Empty
        || resource.PlayerId == Guid.Empty
        || resource.ResourceId == Guid.Empty
        || (resourceIds is not null && resourceIds.Any(static id => id == Guid.Empty));
}
