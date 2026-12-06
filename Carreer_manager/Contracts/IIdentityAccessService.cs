using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Services.AI;

namespace Carreer_manager.Contracts;

/// <summary>
/// Contrat de confiance pour le Membre 5 (IA) et les modules transverses.
/// Ne s'appuie jamais sur un rôle fourni librement par l'interface :
/// vérifie la session active et recharge l'utilisateur, son rôle, son club et ses compétitions depuis le module Auth/Données.
/// </summary>
public interface IIdentityAccessService
{
    Task<IdentityAccessContext> GetCurrentContextAsync(CancellationToken ct = default);
    Task<IdentityAccessContext> GetUserContextAsync(Guid userId, CancellationToken ct = default);
    Task<bool> CanAccessClubAsync(Guid clubId, CancellationToken ct = default);
    Task<bool> CanAccessLeagueAsync(Guid leagueId, CancellationToken ct = default);
    Task<bool> CanAccessCompetitionAsync(Guid competitionId, CancellationToken ct = default);
    Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default);
    Task<AssistantContext?> TryCreateVerifiedAssistantContextAsync(CancellationToken ct = default);
}
