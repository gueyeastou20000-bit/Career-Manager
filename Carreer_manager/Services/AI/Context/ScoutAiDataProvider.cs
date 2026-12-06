using System.Globalization;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Models;
using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Context;

/// <summary>
/// Fournisseur de contexte borné pour Scout AI.
/// N'utilise jamais GetAll(), applique des limites SQL explicites et re-vérifie
/// individuellement chaque ressource découverte par une recherche avant exposition.
/// </summary>
public sealed class ScoutAiDataProvider : IAiContextDataProvider
{
    public const int DefaultSearchLimit = 10;
    public const int DefaultReportLimit = 10;
    public const int DefaultSeasonStatLimit = 5;
    public const int MaxComparisonPlayers = 5;
    public const int MaxSearchScanCandidates = 250;

    private readonly IPlayerRepository _playerRepository;
    private readonly IScoutingReportRepository _reportRepository;
    private readonly IPlayerSeasonStatRepository _seasonStatRepository;
    private readonly IAiContextResourceAuthorizer _resourceAuthorizer;

    public ScoutAiDataProvider(
        IPlayerRepository playerRepository,
        IScoutingReportRepository reportRepository,
        IPlayerSeasonStatRepository seasonStatRepository,
        IAiContextResourceAuthorizer resourceAuthorizer)
    {
        _playerRepository = playerRepository ?? throw new ArgumentNullException(nameof(playerRepository));
        _reportRepository = reportRepository ?? throw new ArgumentNullException(nameof(reportRepository));
        _seasonStatRepository = seasonStatRepository ?? throw new ArgumentNullException(nameof(seasonStatRepository));
        _resourceAuthorizer = resourceAuthorizer ?? throw new ArgumentNullException(nameof(resourceAuthorizer));
    }

    public async Task<IReadOnlyList<AiContextSection?>> GetTargetedSectionsAsync(
        AiContextRequest request,
        UserIdentity trustedIdentity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(trustedIdentity);
        cancellationToken.ThrowIfCancellationRequested();

        return request.Permission switch
        {
            AiPermission.SearchPlayers => await GetPlayerSearchSectionsAsync(request, trustedIdentity, cancellationToken).ConfigureAwait(false),
            AiPermission.ReadScoutingReportSummaries => GetScoutingReportSections(request, cancellationToken),
            AiPermission.ComparePlayers => GetPlayerComparisonSections(request, cancellationToken),
            _ => Array.Empty<AiContextSection?>()
        };
    }

    private async Task<IReadOnlyList<AiContextSection?>> GetPlayerSearchSectionsAsync(
        AiContextRequest request,
        UserIdentity trustedIdentity,
        CancellationToken cancellationToken)
    {
        int targetLimit = ResolveLimit(
            request.MaxItems,
            DefaultSearchLimit,
            SqlitePlayerRepository.MaxSearchLimit);

        AiPlayerSearchFilter? filter = request.SearchFilter;
        var sections = new List<AiContextSection?>(targetLimit);
        int offset = 0;
        int scannedCandidates = 0;

        while (sections.Count < targetLimit
            && scannedCandidates < MaxSearchScanCandidates
            && offset <= SqlitePlayerRepository.MaxSearchOffset)
        {
            cancellationToken.ThrowIfCancellationRequested();

            int remainingScanBudget = MaxSearchScanCandidates - scannedCandidates;
            int pageSize = Math.Min(
                SqlitePlayerRepository.MaxSearchLimit,
                Math.Min(Math.Max(targetLimit, 10), remainingScanBudget));

            IReadOnlyList<Player> candidates = _playerRepository.SearchBounded(
                name: filter?.NameContains,
                clubId: filter?.ClubId ?? request.Resource?.ClubId,
                status: filter?.Status,
                limit: pageSize,
                primaryPosition: filter?.PrimaryPosition,
                offset: offset);

            if (candidates.Count == 0)
                break;

            foreach (Player player in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                scannedCandidates++;

                var discoveredDescriptor = new AiResourceDescriptor(
                    OrganizationId: request.Resource?.OrganizationId,
                    ClubId: player.ClubId,
                    PlayerId: player.Id,
                    ResourceType: "Player",
                    ResourceId: player.Id);

                AiContextResourceDecision decision = await _resourceAuthorizer
                    .CheckAsync(trustedIdentity, discoveredDescriptor, new[] { player.Id }, cancellationToken)
                    .ConfigureAwait(false);

                if (decision.Access != AiContextResourceAccess.Allowed)
                    continue;

                sections.Add(CreatePlayerProfileSection(player));
                if (sections.Count >= targetLimit)
                    break;
            }

            if (candidates.Count < pageSize)
                break;

            offset += candidates.Count;
        }

        return sections;
    }

    private IReadOnlyList<AiContextSection?> GetScoutingReportSections(
        AiContextRequest request,
        CancellationToken cancellationToken)
    {
        Guid? playerId = request.Resource?.PlayerId
            ?? (request.ResourceIds is { Count: 1 } ? request.ResourceIds[0] : null);

        if (playerId is null || playerId == Guid.Empty)
            return Array.Empty<AiContextSection?>();

        int limit = ResolveLimit(
            request.MaxItems,
            DefaultReportLimit,
            SqliteScoutingReportRepository.MaxReportLimit);

        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<ScoutingReport> reports = _reportRepository.GetByPlayerIdBounded(
            playerId.Value,
            limit);

        if (reports.Count == 0)
            return Array.Empty<AiContextSection?>();

        var sections = new List<AiContextSection?>(reports.Count);
        foreach (ScoutingReport report in reports)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sections.Add(new AiContextSection(
                Category: "scouting_report",
                Fields: new Dictionary<string, string?>(StringComparer.Ordinal)
                {
                    ["TechnicalRating"] = report.TechnicalRating.ToString(CultureInfo.InvariantCulture),
                    ["TacticalRating"] = report.TacticalRating.ToString(CultureInfo.InvariantCulture),
                    ["PhysicalRating"] = report.PhysicalRating.ToString(CultureInfo.InvariantCulture),
                    ["MentalRating"] = report.MentalRating.ToString(CultureInfo.InvariantCulture),
                    ["QualitativeNotes"] = report.QualitativeNotes
                },
                Source: new AiContextSource("ScoutingReport", report.Id, report.CreatedAt),
                Sensitivity: AiContextSensitivity.Internal));
        }

        return sections;
    }

    private IReadOnlyList<AiContextSection?> GetPlayerComparisonSections(
        AiContextRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ResourceIds is null || request.ResourceIds.Count < 2 || request.ResourceIds.Count > MaxComparisonPlayers)
            return Array.Empty<AiContextSection?>();

        Guid[] distinctPlayerIds = request.ResourceIds.Distinct().ToArray();
        if (distinctPlayerIds.Length < 2)
            return Array.Empty<AiContextSection?>();

        var playerCandidates = new List<(Player Player, IReadOnlyList<PlayerSeasonStat> ExploitableStats)>();
        var keyPlayerCounts = new Dictionary<SeasonCompetitionKey, int>();

        foreach (Guid playerId in distinctPlayerIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Player? player = _playerRepository.GetById(playerId);
            if (player is null)
                continue;

            IReadOnlyList<PlayerSeasonStat> stats = _seasonStatRepository.GetByPlayerIdBounded(
                playerId,
                DefaultSeasonStatLimit);

            // Seules les statistiques avec minutes strictement positives et saison/compétition
            // renseignées représentent des performances mesurées exploitables.
            PlayerSeasonStat[] exploitableStats = stats
                .Where(static s =>
                    s.MinutesPlayed > 0
                    && !string.IsNullOrWhiteSpace(s.Season)
                    && !string.IsNullOrWhiteSpace(s.Competition))
                .ToArray();

            if (exploitableStats.Length == 0)
                continue;

            playerCandidates.Add((player, exploitableStats));

            foreach (SeasonCompetitionKey key in exploitableStats
                .Select(static s => new SeasonCompetitionKey(s.Season, s.Competition))
                .Distinct())
            {
                keyPlayerCounts[key] = keyPlayerCounts.TryGetValue(key, out int count) ? count + 1 : 1;
            }
        }

        if (playerCandidates.Count < 2)
            return Array.Empty<AiContextSection?>();

        HashSet<SeasonCompetitionKey> comparableKeys = keyPlayerCounts
            .Where(static pair => pair.Value >= 2)
            .Select(static pair => pair.Key)
            .ToHashSet();

        if (comparableKeys.Count == 0)
            return Array.Empty<AiContextSection?>();

        var comparablePlayers = new List<(Player Player, PlayerSeasonStat[] ComparableStats)>();
        foreach ((Player player, IReadOnlyList<PlayerSeasonStat> exploitableStats) in playerCandidates)
        {
            PlayerSeasonStat[] comparableStats = exploitableStats
                .Where(s => comparableKeys.Contains(new SeasonCompetitionKey(s.Season, s.Competition)))
                .ToArray();

            if (comparableStats.Length > 0)
                comparablePlayers.Add((player, comparableStats));
        }

        if (comparablePlayers.Count < 2)
            return Array.Empty<AiContextSection?>();

        var sections = new List<AiContextSection?>();
        foreach ((Player player, PlayerSeasonStat[] comparableStats) in comparablePlayers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sections.Add(CreatePlayerProfileSection(player));

            foreach (PlayerSeasonStat stat in comparableStats)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // MinutesPlayed > 0 est garanti ici : calcul par 90 minutes valide.
                IReadOnlyDictionary<string, double> per90 = stat.GetPer90Stats();
                sections.Add(new AiContextSection(
                    Category: "player_season_stat",
                    Fields: new Dictionary<string, string?>(StringComparer.Ordinal)
                    {
                        ["Season"] = stat.Season,
                        ["Competition"] = stat.Competition,
                        ["MatchesPlayed"] = stat.MatchesPlayed.ToString(CultureInfo.InvariantCulture),
                        ["MinutesPlayed"] = stat.MinutesPlayed.ToString(CultureInfo.InvariantCulture),
                        ["Goals"] = stat.Goals.ToString(CultureInfo.InvariantCulture),
                        ["Assists"] = stat.Assists.ToString(CultureInfo.InvariantCulture),
                        ["ProgressivePasses"] = stat.ProgressivePasses.ToString(CultureInfo.InvariantCulture),
                        ["PassCompletionRate"] = stat.PassCompletionRate.ToString("F2", CultureInfo.InvariantCulture),
                        ["ExpectedGoals"] = stat.ExpectedGoals.ToString("F2", CultureInfo.InvariantCulture),
                        ["DistanceKm"] = stat.DistanceKm.ToString("F2", CultureInfo.InvariantCulture),
                        ["GoalsPer90"] = per90["GoalsPer90"].ToString("F2", CultureInfo.InvariantCulture),
                        ["AssistsPer90"] = per90["AssistsPer90"].ToString("F2", CultureInfo.InvariantCulture),
                        ["ProgressivePassesPer90"] = per90["ProgressivePassesPer90"].ToString("F2", CultureInfo.InvariantCulture),
                        ["ExpectedGoalsPer90"] = per90["ExpectedGoalsPer90"].ToString("F2", CultureInfo.InvariantCulture)
                    },
                    Source: new AiContextSource("PlayerSeasonStat", stat.Id, stat.UpdatedAt),
                    Sensitivity: AiContextSensitivity.Internal));
            }
        }

        return sections;
    }

    private static int ResolveLimit(int? requestedLimit, int defaultLimit, int maxAllowedLimit)
    {
        if (requestedLimit is null)
            return defaultLimit;

        if (requestedLimit.Value <= 0 || requestedLimit.Value > maxAllowedLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(requestedLimit),
                requestedLimit.Value,
                $"La limite demandée doit être comprise entre 1 et {maxAllowedLimit}.");
        }

        return requestedLimit.Value;
    }

    private static AiContextSection CreatePlayerProfileSection(Player player) =>
        new(
            Category: "player_profile",
            Fields: new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["PrimaryPosition"] = player.PrimaryPosition,
                ["StrongFoot"] = player.StrongFoot,
                ["CurrentClub"] = player.CurrentClub,
                ["Status"] = player.Status.ToString()
            },
            Source: new AiContextSource("Player", player.Id, null),
            Sensitivity: AiContextSensitivity.Internal);

    private readonly struct SeasonCompetitionKey(string season, string competition) : IEquatable<SeasonCompetitionKey>
    {
        public string Season { get; } = season.Trim();
        public string Competition { get; } = competition.Trim();

        public bool Equals(SeasonCompetitionKey other) =>
            string.Equals(Season, other.Season, StringComparison.OrdinalIgnoreCase)
            && string.Equals(Competition, other.Competition, StringComparison.OrdinalIgnoreCase);

        public override bool Equals(object? obj) => obj is SeasonCompetitionKey other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(Season),
            StringComparer.OrdinalIgnoreCase.GetHashCode(Competition));
    }
}
