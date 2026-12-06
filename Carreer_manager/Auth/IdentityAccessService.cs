using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.AI;

namespace Carreer_manager.Auth;

/// <summary>
/// Service d'identité et d'autorisation de confiance.
/// Revalide la session active et recharge les droits réels depuis SQLite pour éviter toute usurpation côté UI.
/// </summary>
public sealed class IdentityAccessService : IIdentityAccessService
{
    private readonly ISessionService _session;
    private readonly SessionRepository _sessions;
    private readonly UserRepository _users;
    private readonly ClubRepository _clubs;
    private readonly LeagueRepository _leagues;
    private readonly CompetitionRepository _competitions;

    public IdentityAccessService(
        ISessionService session,
        SessionRepository sessions,
        UserRepository users,
        ClubRepository clubs,
        LeagueRepository leagues,
        CompetitionRepository competitions)
    {
        _session = session;
        _sessions = sessions;
        _users = users;
        _clubs = clubs;
        _leagues = leagues;
        _competitions = competitions;
    }

    public async Task<IdentityAccessContext> GetCurrentContextAsync(CancellationToken ct = default)
    {
        var currentSession = _session.CurrentSession;
        var currentUser = _session.CurrentUser;

        if (currentSession is null || currentUser is null)
        {
            return IdentityAccessContext.Empty(
                IdentityStatusCode.Unauthenticated,
                "Aucun utilisateur authentifié dans la session courante.");
        }

        var dbSession = await _sessions.FindByIdAsync(currentSession.SessionId, ct);
        if (dbSession is null || dbSession.IsRevoked)
        {
            await _session.EndSessionAsync(ct);
            return IdentityAccessContext.Empty(
                IdentityStatusCode.SessionRevoked,
                "La session a été révoquée.");
        }

        if (dbSession.IsExpired())
        {
            await _session.EndSessionAsync(ct);
            return IdentityAccessContext.Empty(
                IdentityStatusCode.SessionExpired,
                "La session a expiré. Une nouvelle connexion est requise.");
        }

        var context = await BuildContextForUserIdAsync(dbSession.UserId, dbSession.ExpiresAt, ct);
        if (!context.CanAccess)
        {
            await _session.EndSessionAsync(ct);
        }

        return context;
    }

    public Task<IdentityAccessContext> GetUserContextAsync(Guid userId, CancellationToken ct = default)
        => BuildContextForUserIdAsync(userId, null, ct);

    public async Task<bool> CanAccessClubAsync(Guid clubId, CancellationToken ct = default)
    {
        var ctx = await GetCurrentContextAsync(ct);
        return ctx.CanAccessClub(clubId);
    }

    public async Task<bool> CanAccessLeagueAsync(Guid leagueId, CancellationToken ct = default)
    {
        var ctx = await GetCurrentContextAsync(ct);
        return ctx.CanAccessLeague(leagueId);
    }

    public async Task<bool> CanAccessCompetitionAsync(Guid competitionId, CancellationToken ct = default)
    {
        var ctx = await GetCurrentContextAsync(ct);
        return ctx.CanAccessCompetition(competitionId);
    }

    public async Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(permission)) return false;
        var ctx = await GetCurrentContextAsync(ct);
        return ctx.HasPermission(permission);
    }

    public async Task<AssistantContext?> TryCreateVerifiedAssistantContextAsync(CancellationToken ct = default)
    {
        var ctx = await GetCurrentContextAsync(ct);
        return ctx.ToVerifiedAssistantContext();
    }

    private async Task<IdentityAccessContext> BuildContextForUserIdAsync(
        Guid userId,
        DateTimeOffset? sessionExpiresAt,
        CancellationToken ct)
    {
        User? user = await _users.FindByIdAsync(userId, ct);
        if (user is null)
        {
            return IdentityAccessContext.Empty(
                IdentityStatusCode.AccountNotFound,
                "Le compte utilisateur n'existe plus en base de données.");
        }

        if (user.Status == AccountStatus.PendingValidation)
        {
            return new IdentityAccessContext(
                IsAuthenticated: false,
                StatusCode: IdentityStatusCode.AccountPendingValidation,
                StatusMessage: "Le compte est en attente de validation administrative.",
                UserId: user.Id,
                FullName: user.FullName,
                Email: user.Email,
                Role: user.Role,
                AccountStatus: user.Status,
                IsAccountActive: false,
                OrganizationId: user.OrganizationId,
                LinkedPlayerId: user.LinkedPlayerId,
                HasGlobalScope: false,
                AttachedClubIds: Array.Empty<Guid>(),
                AccessibleLeagueIds: Array.Empty<Guid>(),
                AccessibleCompetitionIds: Array.Empty<Guid>(),
                Permissions: Array.Empty<string>(),
                SessionExpiresAt: sessionExpiresAt);
        }

        if (user.Status == AccountStatus.Suspended)
        {
            return new IdentityAccessContext(
                IsAuthenticated: false,
                StatusCode: IdentityStatusCode.AccountSuspended,
                StatusMessage: "Le compte est suspendu.",
                UserId: user.Id,
                FullName: user.FullName,
                Email: user.Email,
                Role: user.Role,
                AccountStatus: user.Status,
                IsAccountActive: false,
                OrganizationId: user.OrganizationId,
                LinkedPlayerId: user.LinkedPlayerId,
                HasGlobalScope: false,
                AttachedClubIds: Array.Empty<Guid>(),
                AccessibleLeagueIds: Array.Empty<Guid>(),
                AccessibleCompetitionIds: Array.Empty<Guid>(),
                Permissions: Array.Empty<string>(),
                SessionExpiresAt: sessionExpiresAt);
        }

        bool hasGlobalScope = user.Role is UserRole.Admin or UserRole.SystemAdmin or UserRole.DataModerator;

        var attachedClubIds = (await _users.GetUserClubIdsAsync(user.Id, ct)).ToList();
        if (user.OrganizationId.HasValue && !attachedClubIds.Contains(user.OrganizationId.Value))
        {
            attachedClubIds.Add(user.OrganizationId.Value);
        }

        IReadOnlyList<Guid> accessibleLeagues;
        IReadOnlyList<Guid> accessibleCompetitions;

        if (hasGlobalScope)
        {
            accessibleLeagues = (await _leagues.GetAllAsync(ct)).Select(x => x.League.Id).ToArray();
            accessibleCompetitions = (await _competitions.GetAllAsync(ct)).Select(x => x.Competition.Id).ToArray();
            attachedClubIds = (await _clubs.GetAllAsync(ct)).Select(x => x.Club.Id).ToList();
        }
        else
        {
            var leagueSet = new HashSet<Guid>();
            var compSet = new HashSet<Guid>();

            foreach (var clubId in attachedClubIds)
            {
                var club = await _clubs.FindByIdAsync(clubId, ct);
                if (club?.Club.LeagueId is Guid lid)
                {
                    leagueSet.Add(lid);
                }

                var clubComps = await _competitions.GetForClubAsync(clubId, ct);
                foreach (var (cp, _, _) in clubComps)
                {
                    compSet.Add(cp.Id);
                    if (cp.LeagueId.HasValue)
                    {
                        leagueSet.Add(cp.LeagueId.Value);
                    }
                }
            }

            accessibleLeagues = leagueSet.ToArray();
            accessibleCompetitions = compSet.ToArray();
        }

        var permissions = ResolvePermissions(user.Role);

        return new IdentityAccessContext(
            IsAuthenticated: true,
            StatusCode: IdentityStatusCode.Authenticated,
            StatusMessage: "Identité et périmètre vérifiés.",
            UserId: user.Id,
            FullName: user.FullName,
            Email: user.Email,
            Role: user.Role,
            AccountStatus: user.Status,
            IsAccountActive: true,
            OrganizationId: user.OrganizationId,
            LinkedPlayerId: user.LinkedPlayerId,
            HasGlobalScope: hasGlobalScope,
            AttachedClubIds: attachedClubIds.Distinct().ToArray(),
            AccessibleLeagueIds: accessibleLeagues,
            AccessibleCompetitionIds: accessibleCompetitions,
            Permissions: permissions,
            SessionExpiresAt: sessionExpiresAt);
    }

    public static IReadOnlyList<string> ResolvePermissions(UserRole role) => role switch
    {
        UserRole.Player => new[]
        {
            "profile.self.read",
            "profile.self.write",
            "player.self.read",
            "clubs.read",
            "competitions.read"
        },
        UserRole.Scout => new[]
        {
            "profile.self.read",
            "profile.self.write",
            "players.read",
            "reports.read",
            "reports.write",
            "clubs.read",
            "competitions.read",
            "ai.scout.use"
        },
        UserRole.Analyst => new[]
        {
            "profile.self.read",
            "profile.self.write",
            "players.read",
            "stats.read",
            "reports.read",
            "clubs.read",
            "competitions.read",
            "ai.scout.use"
        },
        UserRole.VideoAnalyst => new[]
        {
            "profile.self.read",
            "profile.self.write",
            "players.read",
            "pitchevents.read",
            "pitchevents.write",
            "reports.read",
            "clubs.read",
            "competitions.read",
            "ai.scout.use"
        },
        UserRole.Manager => new[]
        {
            "profile.self.read",
            "profile.self.write",
            "players.read",
            "players.write",
            "reports.read",
            "clubs.read",
            "competitions.read",
            "ai.scout.use"
        },
        UserRole.DataModerator => new[]
        {
            "profile.self.read",
            "profile.self.write",
            "players.read",
            "players.validate",
            "audit.read",
            "audit.write",
            "clubs.read",
            "clubs.manage",
            "competitions.read",
            "competitions.manage",
            "ai.scout.use",
            "ai.admin.use"
        },
        UserRole.Admin => new[]
        {
            "profile.self.read",
            "profile.self.write",
            "players.read",
            "players.write",
            "players.validate",
            "clubs.read",
            "clubs.manage",
            "competitions.read",
            "competitions.manage",
            "users.read",
            "users.manage",
            "audit.read",
            "ai.scout.use",
            "ai.admin.use"
        },
        UserRole.SystemAdmin => new[]
        {
            "profile.self.read",
            "profile.self.write",
            "players.read",
            "players.write",
            "players.validate",
            "clubs.read",
            "clubs.manage",
            "competitions.read",
            "competitions.manage",
            "users.read",
            "users.manage",
            "roles.assign",
            "sessions.manage",
            "audit.read",
            "audit.write",
            "ai.scout.use",
            "ai.admin.use"
        },
        _ => Array.Empty<string>()
    };
}
