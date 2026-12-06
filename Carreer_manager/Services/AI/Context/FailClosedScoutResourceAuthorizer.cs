using Carreer_manager.Enums;
using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Context;

/// <summary>
/// Contrôleur de périmètre fermé par défaut pour Scout AI.
/// Aucune source fiable d'affectation organisation/club/joueur n'existe actuellement
/// dans le modèle de données : les requêtes valides retournent Unverifiable (jamais Allowed).
///
/// Conditions requises pour remplacer Unverifiable par une vérification réelle :
/// 1. Modéliser et persister le rattachement vérifiable entre un utilisateur Scout et les
///    organisations, clubs ou joueurs autorisés (ex. table d'affectation ou mandats).
/// 2. Alimenter UserIdentity via le système d'authentification (membre 3) avec une
///    identité vérifiée portant les revendications fiables nécessaires.
/// 3. Implémenter un IAiContextResourceAuthorizer dédié qui vérifie chaque identifiant
///    demandé (y compris lors de la découverte par recherche) contre cette source persistée.
/// </summary>
public sealed class FailClosedScoutResourceAuthorizer : IAiContextResourceAuthorizer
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
            || trustedIdentity.Role != UserRole.Scout)
        {
            return Task.FromResult(AiContextResourceDecision.Deny);
        }

        if (resource is null || IsEmptyDescriptor(resource) || HasEmptyGuid(resource, resourceIds))
        {
            return Task.FromResult(AiContextResourceDecision.Deny);
        }

        // Aucune table ni revendication fiable ne prouve actuellement le rattachement
        // d'un Scout à un club, une organisation ou un joueur cible.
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
