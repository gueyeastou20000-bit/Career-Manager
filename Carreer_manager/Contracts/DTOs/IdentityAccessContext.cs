using Carreer_manager.Domain.Enums;
using Carreer_manager.Services.AI;

namespace Carreer_manager.Contracts.DTOs;

public enum IdentityStatusCode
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
/// Contexte d'identité et de périmètre vérifié côté serveur/base de données pour les modules tiers et l'IA (Membre 5).
/// </summary>
public sealed record IdentityAccessContext(
    bool IsAuthenticated,
    IdentityStatusCode StatusCode,
    string? StatusMessage,
    Guid? UserId,
    string? FullName,
    string? Email,
    UserRole? Role,
    AccountStatus? AccountStatus,
    bool IsAccountActive,
    Guid? OrganizationId,
    Guid? LinkedPlayerId,
    bool HasGlobalScope,
    IReadOnlyList<Guid> AttachedClubIds,
    IReadOnlyList<Guid> AccessibleLeagueIds,
    IReadOnlyList<Guid> AccessibleCompetitionIds,
    IReadOnlyList<string> Permissions,
    DateTimeOffset? SessionExpiresAt = null
)
{
    public bool CanAccess => IsAuthenticated && StatusCode == IdentityStatusCode.Authenticated && IsAccountActive;

    public bool HasPermission(string permission)
        => CanAccess && Permissions.Contains(permission, StringComparer.OrdinalIgnoreCase);

    public bool CanAccessClub(Guid clubId)
        => CanAccess && (HasGlobalScope || OrganizationId == clubId || AttachedClubIds.Contains(clubId));

    public bool CanAccessLeague(Guid leagueId)
        => CanAccess && (HasGlobalScope || AccessibleLeagueIds.Contains(leagueId));

    public bool CanAccessCompetition(Guid competitionId)
        => CanAccess && (HasGlobalScope || AccessibleCompetitionIds.Contains(competitionId));

    public AssistantContext? ToVerifiedAssistantContext()
    {
        if (!CanAccess || UserId is null || Role is null)
        {
            return null;
        }

        return new AssistantContext(
            RequesterUserId: UserId.Value,
            RequesterRole: Role.Value,
            OrganizationId: OrganizationId,
            PlayerId: LinkedPlayerId);
    }

    public static IdentityAccessContext Empty(IdentityStatusCode status, string message) => new(
        IsAuthenticated: false,
        StatusCode: status,
        StatusMessage: message,
        UserId: null,
        FullName: null,
        Email: null,
        Role: null,
        AccountStatus: null,
        IsAccountActive: false,
        OrganizationId: null,
        LinkedPlayerId: null,
        HasGlobalScope: false,
        AttachedClubIds: Array.Empty<Guid>(),
        AccessibleLeagueIds: Array.Empty<Guid>(),
        AccessibleCompetitionIds: Array.Empty<Guid>(),
        Permissions: Array.Empty<string>(),
        SessionExpiresAt: null);
}
