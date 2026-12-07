using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Historique des performances, évolution et données de comparaison des joueurs.
/// </summary>
public sealed class PerformanceHistoryService : IPerformanceHistoryService
{
    private const string NoCompetition = "Hors compétition";

    private readonly IMatchService _matches;
    private readonly IMatchPerformanceRepository _performances;
    private readonly IPlayerRatingService _ratings;
    private readonly IPlayerRepository _players;
    private readonly IPlayerSeasonStatRepository _seasonStats;

    public PerformanceHistoryService(
        IMatchService matches,
        IMatchPerformanceRepository performances,
        IPlayerRatingService ratings,
        IPlayerRepository players,
        IPlayerSeasonStatRepository seasonStats)
    {
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _performances = performances ?? throw new ArgumentNullException(nameof(performances));
        _ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _seasonStats = seasonStats ?? throw new ArgumentNullException(nameof(seasonStats));
    }

    public IReadOnlyList<Player> GetPlayers(string? search = null) =>
        (string.IsNullOrWhiteSpace(search) ? _players.GetAll() : _players.Search(name: search.Trim()))
            .OrderBy(p => p.FullName, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    public IReadOnlyList<string> GetPlayerSeasons(Guid playerId) =>
        LoadEntries(playerId)
            .Select(e => e.Season)
            .Where(s => !string.IsNullOrEmpty(s))
            .Distinct()
            .OrderByDescending(s => s, StringComparer.Ordinal)
            .ToList();

    public PlayerPerformanceHistory GetHistory(Guid playerId, string? season = null)
    {
        var player = _players.GetById(playerId) ?? throw new KeyNotFoundException("Joueur introuvable.");
        var entries = Filter(LoadEntries(playerId), season);
        var (average, rated) = RatingAverage(entries);
        return new PlayerPerformanceHistory(
            playerId,
            player.FullName,
            string.IsNullOrWhiteSpace(season) ? null : season,
            entries,
            StatTotals.From(entries.Select(e => e.Performance)),
            average,
            rated);
    }

    public IReadOnlyList<PlayerSeasonSummary> GetSeasonSummaries(Guid playerId) =>
        LoadEntries(playerId)
            .Where(e => !string.IsNullOrEmpty(e.Season))
            .GroupBy(e => e.Season)
            .OrderByDescending(g => g.Key, StringComparer.Ordinal)
            .Select(g =>
            {
                var list = g.ToList();
                var (average, rated) = RatingAverage(list);
                return new PlayerSeasonSummary(
                    g.Key,
                    list.Select(e => e.CompetitionName).Distinct().OrderBy(c => c).ToList(),
                    StatTotals.From(list.Select(e => e.Performance)),
                    average,
                    rated);
            })
            .ToList();

    public PerformanceSeries GetSeries(Guid playerId, PerformanceMetric metric, string? season = null)
    {
        var entries = Filter(LoadEntries(playerId), season)
            .Where(e => e.Performance.MinutesPlayed > 0 || metric == PerformanceMetric.Minutes)
            .ToList();

        var values = entries.Select(e => Value(e, metric)).ToList();
        var points = new List<PerformancePoint>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            var window = values.Skip(Math.Max(0, i - PerformanceSeries.MovingAverageWindow + 1))
                .Take(Math.Min(i + 1, PerformanceSeries.MovingAverageWindow))
                .Where(v => v.HasValue)
                .Select(v => v!.Value)
                .ToList();
            double? moving = values[i].HasValue && window.Count > 0 ? Math.Round(window.Average(), 2) : null;
            var e = entries[i];
            points.Add(new PerformancePoint(e.Date, $"{e.DateLabel} · {e.OpponentName}", values[i], moving));
        }

        return new PerformanceSeries(playerId, metric, PerformanceMetricLabels.Label(metric), points);
    }

    public IReadOnlyList<PlayerComparisonRow> Compare(IEnumerable<Guid> playerIds, string? season = null)
    {
        ArgumentNullException.ThrowIfNull(playerIds);
        var rows = new List<PlayerComparisonRow>();
        foreach (var id in playerIds.Distinct())
        {
            var player = _players.GetById(id);
            if (player is null) continue;
            var entries = Filter(LoadEntries(id), season);
            var totals = StatTotals.From(entries.Select(e => e.Performance));
            var (average, rated) = RatingAverage(entries);
            rows.Add(new PlayerComparisonRow(id, player.FullName, player.PrimaryPosition, totals, totals.Per90, average, rated));
        }
        return rows;
    }

    public IReadOnlyList<PlayerSeasonStat> RefreshSeasonStats(Guid playerId)
    {
        if (_players.GetById(playerId) is null) throw new KeyNotFoundException("Joueur introuvable.");

        var result = new List<PlayerSeasonStat>();
        var groups = LoadEntries(playerId)
            .Where(e => e.MatchId.HasValue && !string.IsNullOrEmpty(e.Season))
            .GroupBy(e => (e.Season, e.CompetitionName));

        foreach (var group in groups)
        {
            var totals = StatTotals.From(group.Select(e => e.Performance));
            var stat = _seasonStats.Get(playerId, group.Key.Season, group.Key.CompetitionName) ?? new PlayerSeasonStat
            {
                PlayerId = playerId,
                Season = group.Key.Season,
                Competition = group.Key.CompetitionName
            };
            stat.MatchesPlayed = totals.Matches;
            stat.MinutesPlayed = totals.Minutes;
            stat.Goals = totals.Goals;
            stat.Assists = totals.Assists;
            stat.ProgressivePasses = totals.ProgressivePasses;
            stat.PassCompletionRate = totals.PassAccuracyPct ?? 0;
            stat.ExpectedGoals = totals.ExpectedGoals ?? 0;
            stat.DistanceKm = totals.DistanceKm ?? 0;
            stat.UpdatedAt = DateTimeOffset.UtcNow;
            _seasonStats.Upsert(stat);
            result.Add(stat);
        }

        return result.OrderBy(s => s.Season, StringComparer.Ordinal).ThenBy(s => s.Competition).ToList();
    }

    /// <summary>
    /// Performances prises en compte : matchs terminés, et performances historiques
    /// enregistrées sans match. Triées du plus ancien au plus récent.
    /// </summary>
    private List<PerformanceHistoryEntry> LoadEntries(Guid playerId)
    {
        var ratingsByMatch = _ratings.GetPlayerHistory(playerId)
            .Where(v => v.IsCurrent)
            .GroupBy(v => v.Rating.MatchId)
            .ToDictionary(g => g.Key, g => g.Select(v => v.Rating.Overall).ToList());

        var overviews = new Dictionary<Guid, MatchOverview?>();
        var entries = new List<PerformanceHistoryEntry>();

        foreach (var p in _performances.GetByPlayerId(playerId))
        {
            if (p.MatchId is not Guid matchId)
            {
                entries.Add(new PerformanceHistoryEntry(p, null, p.MatchDate, string.Empty, NoCompetition,
                    string.IsNullOrWhiteSpace(p.Opponent) ? "Adversaire inconnu" : p.Opponent,
                    p.TeamSide, "—", null, 0));
                continue;
            }

            if (!overviews.TryGetValue(matchId, out var overview))
                overviews[matchId] = overview = _matches.GetOverview(matchId);
            if (overview is null || overview.Match.Status != MatchStatus.Finished) continue;

            var match = overview.Match;
            var side = p.TeamSide ?? TeamSide.Home;
            var opponentSide = side == TeamSide.Home ? TeamSide.Away : TeamSide.Home;
            ratingsByMatch.TryGetValue(matchId, out var overalls);

            entries.Add(new PerformanceHistoryEntry(
                p,
                matchId,
                DateOnly.FromDateTime(match.KickoffAt.LocalDateTime),
                match.Season,
                overview.Competition?.Name ?? NoCompetition,
                overview.GetTeamName(opponentSide),
                p.TeamSide,
                Result(match.GetScore(side), match.GetScore(opponentSide)),
                overalls is { Count: > 0 } ? Math.Round(overalls.Average(), 1) : null,
                overalls?.Count ?? 0));
        }

        return entries.OrderBy(e => e.Date).ThenBy(e => e.Performance.Id).ToList();
    }

    private static List<PerformanceHistoryEntry> Filter(List<PerformanceHistoryEntry> entries, string? season) =>
        string.IsNullOrWhiteSpace(season)
            ? entries
            : entries.Where(e => e.Season == season.Trim()).ToList();

    /// <summary>Moyenne des notes par match : chaque match évalué compte pour un.</summary>
    private static (double? Average, int Rated) RatingAverage(IReadOnlyCollection<PerformanceHistoryEntry> entries)
    {
        var rated = entries.Where(e => e.AverageRating.HasValue).Select(e => e.AverageRating!.Value).ToList();
        return rated.Count == 0 ? (null, 0) : (Math.Round(rated.Average(), 1), rated.Count);
    }

    private static string Result(int? own, int? other)
    {
        if (own is not int o || other is not int a) return "—";
        string letter = o > a ? "V" : o < a ? "D" : "N";
        return $"{letter} {o}-{a}";
    }

    private static double? Value(PerformanceHistoryEntry e, PerformanceMetric metric)
    {
        var p = e.Performance;
        return metric switch
        {
            PerformanceMetric.Rating => e.AverageRating,
            PerformanceMetric.Minutes => p.MinutesPlayed,
            PerformanceMetric.Goals => p.Goals,
            PerformanceMetric.Assists => p.Assists,
            PerformanceMetric.Shots => p.Shots,
            PerformanceMetric.ExpectedGoals => p.ExpectedGoals,
            PerformanceMetric.PassAccuracy => p.PassAccuracyPct,
            PerformanceMetric.DuelSuccess => p.DuelsTotal > 0 ? Math.Round(100.0 * p.DuelsWon / p.DuelsTotal, 1) : null,
            PerformanceMetric.DefensiveActions => p.Tackles + p.Interceptions,
            PerformanceMetric.DistanceKm => p.DistanceKm,
            _ => null
        };
    }
}
