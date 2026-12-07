using System.Globalization;
using Carreer_manager.Contracts;
using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Carreer_manager.Services.AI.Admin.Identity;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;
using Carreer_manager.Services.AI.Orchestration;
using AccountStatus = Carreer_manager.Domain.Enums.AccountStatus;
using CanonicalUserRole = Carreer_manager.Domain.Enums.UserRole;
using LegacyUserRole = Carreer_manager.Enums.UserRole;

namespace Carreer_manager.Services.AI.Manager;

/// <summary>Adapts the authenticated application session into a persisted, trusted AI identity.</summary>
public sealed class ManagerCurrentIdentityProvider : ICurrentIdentityProvider
{
    private readonly ISessionService _sessions;
    private readonly UserRepository _users;

    public ManagerCurrentIdentityProvider(ISessionService sessions, UserRepository users)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _users = users ?? throw new ArgumentNullException(nameof(users));
    }

    public async Task<UserIdentity?> GetCurrentIdentityAsync(CancellationToken cancellationToken = default)
    {
        if (!await _sessions.ValidateCurrentSessionAsync(cancellationToken).ConfigureAwait(false)
            || _sessions.CurrentUser is not { } current)
            return null;
        User? persisted = await _users.FindByIdAsync(current.Id, cancellationToken).ConfigureAwait(false);
        if (persisted is null || persisted.Status != AccountStatus.Active
            || persisted.CanonicalRole != CanonicalUserRole.Manager || persisted.Role != CanonicalUserRole.Manager)
            return null;

        IReadOnlyList<Guid> clubs = await _users.GetUserClubIdsAsync(persisted.Id, cancellationToken).ConfigureAwait(false);
        return new UserIdentity(
            persisted.Id,
            IsAuthenticated: true,
            IsActive: true,
            Role: LegacyUserRole.Manager,
            OrganizationId: persisted.OrganizationId,
            CanonicalRole: M3CanonicalRole.Manager,
            IsAccountActive: true,
            AttachedClubIds: clubs);
    }
}

/// <summary>Allows context reads only for club IDs explicitly assigned to the persisted Manager.</summary>
public sealed class ManagerClubContextAuthorizer(UserRepository users) : IAiContextResourceAuthorizer
{
    private readonly UserRepository _users = users ?? throw new ArgumentNullException(nameof(users));

    public async Task<AiContextResourceDecision> CheckAsync(
        UserIdentity trustedIdentity,
        AiResourceDescriptor resource,
        IReadOnlyList<Guid> resourceIds,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(trustedIdentity);
        ArgumentNullException.ThrowIfNull(resource);
        if (trustedIdentity.CanonicalRole != M3CanonicalRole.Manager
            || resource.ResourceType != "ManagerClubAnalysis"
            || resourceIds.Count is < 1 or > 32
            || resourceIds.Any(static id => id == Guid.Empty))
            return AiContextResourceDecision.Deny;

        IReadOnlyList<Guid> assigned = await _users.GetUserClubIdsAsync(
            trustedIdentity.UserId, cancellationToken).ConfigureAwait(false);
        return resourceIds.All(id => assigned.Contains(id))
            ? AiContextResourceDecision.Allow
            : AiContextResourceDecision.Deny;
    }
}

/// <summary>Builds bounded aggregate squad and performance context through application repositories.</summary>
public sealed class ManagerAiContextDataProvider : IAiContextDataProvider
{
    private readonly UserRepository _users;
    private readonly IClubRepository _clubs;
    private readonly IPlayerRepository _players;
    private readonly IMatchPerformanceRepository _performances;

    public ManagerAiContextDataProvider(
        UserRepository users,
        IClubRepository clubs,
        IPlayerRepository players,
        IMatchPerformanceRepository performances)
    {
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _clubs = clubs ?? throw new ArgumentNullException(nameof(clubs));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _performances = performances ?? throw new ArgumentNullException(nameof(performances));
    }

    public async Task<IReadOnlyList<AiContextSection?>> GetTargetedSectionsAsync(
        AiContextRequest request,
        UserIdentity trustedIdentity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(trustedIdentity);
        if (trustedIdentity.CanonicalRole != M3CanonicalRole.Manager
            || request.Resource?.ResourceType != "ManagerClubAnalysis"
            || request.ResourceIds is not { Count: > 0 and <= 32 })
            return Array.Empty<AiContextSection?>();

        IReadOnlyList<Guid> assigned = await _users.GetUserClubIdsAsync(
            trustedIdentity.UserId, cancellationToken).ConfigureAwait(false);
        if (request.ResourceIds.Any(id => !assigned.Contains(id)))
            return Array.Empty<AiContextSection?>();
        Guid? primaryClubId = _users.GetPrimaryClubId(trustedIdentity.UserId);

        var sections = new List<AiContextSection?>();
        foreach (Guid clubId in request.ResourceIds.Distinct())
        {
            cancellationToken.ThrowIfCancellationRequested();
            Club? club = _clubs.GetById(clubId);
            if (club is null) return Array.Empty<AiContextSection?>();
            IReadOnlyList<Player> players = _players.GetByClubId(clubId);
            MatchPerformance[] performances = players
                .SelectMany(player => _performances.GetByPlayerId(player.Id))
                .Where(performance => performance.MinutesPlayed > 0)
                .ToArray();

            string positions = string.Join(", ", players
                .GroupBy(player => string.IsNullOrWhiteSpace(player.PrimaryPosition) ? "Non renseigné" : player.PrimaryPosition.Trim())
                .OrderBy(group => group.Key, StringComparer.OrdinalIgnoreCase)
                .Select(group => $"{group.Key}: {group.Count()}"));
            var fields = new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["ClubName"] = club.Name,
                ["IsPrimaryClub"] = primaryClubId == clubId ? "true" : "false",
                ["RosterCount"] = Number(players.Count),
                ["PositionCounts"] = positions,
                ["PerformanceRecords"] = Number(performances.Length),
                ["MinutesPlayed"] = performances.Length == 0 ? null : Number(performances.Sum(item => item.MinutesPlayed)),
                ["Goals"] = performances.Length == 0 ? null : Number(performances.Sum(item => item.Goals)),
                ["Assists"] = performances.Length == 0 ? null : Number(performances.Sum(item => item.Assists)),
                ["PassesCompleted"] = performances.Length == 0 ? null : Number(performances.Sum(item => item.PassesCompleted)),
                ["PassesAttempted"] = performances.Length == 0 ? null : Number(performances.Sum(item => item.PassesAttempted)),
                ["Interceptions"] = performances.Length == 0 ? null : Number(performances.Sum(item => item.Interceptions)),
                ["Tackles"] = performances.Length == 0 ? null : Number(performances.Sum(item => item.Tackles))
            };
            sections.Add(new AiContextSection(
                "effectif_et_performances_agregees",
                fields,
                new AiContextSource("manager_authorized_club", clubId),
                AiContextSensitivity.Internal));
        }
        return sections;
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Manager-facing question service; identity and club scope always come from the active session.</summary>
public sealed class ManagerAiAnalysisService
{
    private const int MaximumQuestionCharacters = 512;
    private readonly ISessionService _sessions;
    private readonly UserRepository _users;
    private readonly IAiOrchestrator _orchestrator;

    public ManagerAiAnalysisService(ISessionService sessions, UserRepository users, IAiOrchestrator orchestrator)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
    }

    public async Task<AiOrchestrationResult> AnalyzeAsync(string question, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(question) || question.Length > MaximumQuestionCharacters)
            return AiOrchestrationResult.Failure(AiContextStatus.InvalidRequest, "invalid_request", null);
        if (!await _sessions.ValidateCurrentSessionAsync(cancellationToken).ConfigureAwait(false)
            || _sessions.CurrentUser is not { } current)
            return AiOrchestrationResult.Failure(AiContextStatus.Denied, "access_denied", null);

        User? user = await _users.FindByIdAsync(current.Id, cancellationToken).ConfigureAwait(false);
        if (user is null || user.Status != AccountStatus.Active
            || user.CanonicalRole != CanonicalUserRole.Manager || user.Role != CanonicalUserRole.Manager)
            return AiOrchestrationResult.Failure(AiContextStatus.Denied, "access_denied", null);
        Guid? primaryClubId = _users.GetPrimaryClubId(user.Id);
        if (primaryClubId is null)
            return AiOrchestrationResult.Failure(AiContextStatus.Unavailable, "manager_club_scope_missing", null);
        Guid[] primaryClubScope = [primaryClubId.Value];

        return await _orchestrator.ExecuteAsync(new AiOrchestrationRequest(
            AiOrchestrationOperation.ManagerTeamAnalysis,
            new AiResourceDescriptor(ResourceType: "ManagerClubAnalysis"),
            primaryClubScope,
            question,
            MaxItems: 1), cancellationToken).ConfigureAwait(false);
    }
}
