using Carreer_manager.Enums;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;

namespace Carreer_manager.Services.AI.Admin.Authorization;

/// <summary>
/// Contrôleur de périmètre fermé par défaut pour le BackOffice Admin Assistant.
/// Aucune source fiable d'affectation de périmètre M3/M4 n'existe actuellement :
/// les requêtes valides retournent Unverifiable (jamais Allowed).
/// </summary>
public sealed class FailClosedAdminResourceAuthorizer : IAiContextResourceAuthorizer
{
    public Task<AiContextResourceDecision> CheckAsync(
        UserIdentity trustedIdentity,
        AiResourceDescriptor resource,
        IReadOnlyList<Guid> resourceIds,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (trustedIdentity is null
            || !trustedIdentity.IsAuthenticated
            || !trustedIdentity.IsActive
            || trustedIdentity.UserId == Guid.Empty
            || trustedIdentity.Role is not (UserRole.DataModerator or UserRole.SystemAdmin))
        {
            return Task.FromResult(AiContextResourceDecision.Deny);
        }

        if (resource is null || IsEmptyDescriptor(resource) || HasEmptyGuid(resource, resourceIds))
        {
            return Task.FromResult(AiContextResourceDecision.Deny);
        }

        return Task.FromResult(AiContextResourceDecision.CannotVerify);
    }

    private static bool IsEmptyDescriptor(AiResourceDescriptor resource) =>
        resource.OrganizationId is null
        && resource.ClubId is null
        && resource.PlayerId is null
        && resource.ResourceId is null
        && string.IsNullOrWhiteSpace(resource.ResourceType);

    private static bool HasEmptyGuid(AiResourceDescriptor resource, IReadOnlyList<Guid>? resourceIds) =>
        resource.OrganizationId == Guid.Empty
        || resource.ClubId == Guid.Empty
        || resource.PlayerId == Guid.Empty
        || resource.ResourceId == Guid.Empty
        || (resourceIds is not null && resourceIds.Any(static id => id == Guid.Empty));
}
