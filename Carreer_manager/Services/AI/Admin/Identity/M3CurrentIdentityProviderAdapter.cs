using Carreer_manager.Enums;
using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Admin.Identity;

/// <summary>
/// Adaptateur de confiance entre <see cref="IM3IdentityAccessService"/> (contrat M3)
/// et <see cref="ICurrentIdentityProvider"/> (contrat M5).
/// Conserve <see cref="M3CanonicalRole"/> sur <see cref="UserIdentity"/> sans perte d'information
/// ni conversion artificielle d'Admin ou d'Analyst.
/// Fail-closed : retourne null si le contexte est absent, non authentifié, inactif ou invalide.
/// </summary>
public sealed class M3CurrentIdentityProviderAdapter : ICurrentIdentityProvider
{
    private readonly IM3IdentityAccessService _identityAccessService;

    public M3CurrentIdentityProviderAdapter(IM3IdentityAccessService identityAccessService)
    {
        _identityAccessService = identityAccessService ?? throw new ArgumentNullException(nameof(identityAccessService));
    }

    public async Task<UserIdentity?> GetCurrentIdentityAsync(CancellationToken cancellationToken = default)
    {
        M3IdentityContext? context = await GetVerifiedContextAsync(cancellationToken).ConfigureAwait(false);
        if (context is null || context.UserId is not { } userId || context.Role is not { } canonicalRole)
            return null;

        // Conserve toujours le rôle canonique M3 ; le rôle legacy n'est renseigné que
        // lorsqu'une correspondance exacte existe (sinon default, jamais une élévation).
        M3RoleMapper.TryMapToLegacyRole(canonicalRole, out UserRole legacyRole);

        return new UserIdentity(
            UserId: userId,
            IsAuthenticated: true,
            IsActive: true,
            Role: legacyRole,
            OrganizationId: context.OrganizationId == Guid.Empty ? null : context.OrganizationId,
            PlayerId: context.LinkedPlayerId == Guid.Empty ? null : context.LinkedPlayerId,
            CanonicalRole: canonicalRole,
            IsAccountActive: context.IsAccountActive,
            LinkedPlayerId: context.LinkedPlayerId == Guid.Empty ? null : context.LinkedPlayerId,
            Permissions: context.Permissions?.ToArray() ?? Array.Empty<string>(),
            HasGlobalScope: context.HasGlobalScope,
            AttachedClubIds: context.AttachedClubIds?.ToArray() ?? Array.Empty<Guid>(),
            AccessibleLeagueIds: context.AccessibleLeagueIds?.ToArray() ?? Array.Empty<Guid>(),
            AccessibleCompetitionIds: context.AccessibleCompetitionIds?.ToArray() ?? Array.Empty<Guid>());
    }

    public async Task<M3IdentityContext?> GetVerifiedContextAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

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
            return null;
        }

        if (context is null
            || !context.CanAccess
            || context.UserId is not { } userId
            || userId == Guid.Empty
            || context.Role is not { } canonicalRole
            || !Enum.IsDefined(canonicalRole))
        {
            return null;
        }

        return context;
    }
}
