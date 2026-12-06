using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Enregistrement et consultation des statistiques objectives d'un match.
/// </summary>
public sealed class MatchStatisticsService : IMatchStatisticsService
{
    private readonly IMatchRepository _matches;
    private readonly IMatchPerformanceRepository _performances;
    private readonly IPlayerRepository _players;
    private readonly IMatchReferenceDataReader _references;

    public MatchStatisticsService(
        IMatchRepository matches,
        IMatchPerformanceRepository performances,
        IPlayerRepository players,
        IMatchReferenceDataReader references)
    {
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _performances = performances ?? throw new ArgumentNullException(nameof(performances));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _references = references ?? throw new ArgumentNullException(nameof(references));
    }

    public MatchTeamStatistics GetTeamStatistics(Guid matchId)
    {
        var stats = _matches.GetTeamStats(matchId);
        return new MatchTeamStatistics(
            stats.FirstOrDefault(s => s.Side == TeamSide.Home),
            stats.FirstOrDefault(s => s.Side == TeamSide.Away));
    }

    public void SaveTeamStatistics(Guid matchId, MatchTeamStats? home, MatchTeamStats? away)
    {
        var match = RequireMatch(matchId);
        RequirePlayedOrLive(match);

        var errors = new List<string>();
        if (home is not null)
        {
            home.MatchId = matchId;
            home.Side = TeamSide.Home;
            errors.AddRange(PerformanceRules.Validate(home, away));
        }
        if (away is not null)
        {
            away.MatchId = matchId;
            away.Side = TeamSide.Away;
            errors.AddRange(PerformanceRules.Validate(away, null));
        }
        MatchValidationException.ThrowIfAny(errors.Distinct().ToList());

        foreach (var stats in new[] { home, away }.OfType<MatchTeamStats>())
        {
            stats.UpdatedAt = DateTimeOffset.UtcNow;
            _matches.UpsertTeamStats(stats);
        }
    }

    public IReadOnlyList<PlayerMatchStatLine> GetPlayerStatistics(Guid matchId) =>
        _performances.GetByMatchId(matchId)
            .Select(p => new PlayerMatchStatLine(p, _players.GetById(p.PlayerId)?.FullName ?? "Joueur supprimé"))
            .ToList();

    public IReadOnlyList<MatchPerformance> GetPlayerPerformances(Guid playerId) =>
        _performances.GetByPlayerId(playerId);

    public MatchPerformance SavePlayerPerformance(MatchPerformance performance)
    {
        ArgumentNullException.ThrowIfNull(performance);
        if (!performance.MatchId.HasValue)
            throw new MatchValidationException("La performance doit être rattachée à un match.");

        var match = RequireMatch(performance.MatchId.Value);
        RequirePlayedOrLive(match);

        performance.Position = performance.Position?.Trim().ToUpperInvariant() ?? string.Empty;
        var errors = PerformanceRules.Validate(performance);
        if (_players.GetById(performance.PlayerId) is null)
            errors.Add("Le joueur n'existe pas.");
        MatchValidationException.ThrowIfAny(errors);

        // Date et adversaire sont dérivés du match pour rester cohérents.
        var side = performance.TeamSide!.Value;
        var opponentClub = _references.GetClub(match.GetClubId(side == TeamSide.Home ? TeamSide.Away : TeamSide.Home));
        performance.MatchDate = DateOnly.FromDateTime(match.KickoffAt.ToLocalTime().DateTime);
        performance.Opponent = opponentClub?.Name ?? string.Empty;

        var existing = _performances.GetByMatchAndPlayer(match.Id, performance.PlayerId);
        if (existing is null)
        {
            _performances.Add(performance);
        }
        else
        {
            performance.Id = existing.Id;
            _performances.Update(performance);
        }

        return performance;
    }

    public void DeletePlayerPerformance(Guid performanceId)
    {
        if (!_performances.Delete(performanceId))
            throw new KeyNotFoundException("Performance introuvable.");
    }

    public IReadOnlyList<string> GetConsistencyWarnings(Guid matchId)
    {
        var warnings = new List<string>();
        var match = _matches.GetById(matchId);
        if (match is null) return warnings;

        var performances = _performances.GetByMatchId(matchId);
        foreach (var side in new[] { TeamSide.Home, TeamSide.Away })
        {
            int goals = performances.Where(p => p.TeamSide == side).Sum(p => p.Goals);
            if (match.GetScore(side) is { } score && goals > score)
                warnings.Add($"{MatchLabels.Side(side)} : {goals} but(s) attribué(s) aux joueurs pour un score de {score}.");

            int starters = performances.Count(p => p.TeamSide == side && p.IsStarter);
            if (starters > 11)
                warnings.Add($"{MatchLabels.Side(side)} : {starters} titulaires déclarés (11 maximum).");
        }

        var teamStats = GetTeamStatistics(matchId);
        if (teamStats.Home?.PossessionPct is { } h && teamStats.Away?.PossessionPct is { } a &&
            Math.Abs(h + a - 100) > PerformanceRules.PossessionTolerance)
            warnings.Add("La possession des deux équipes ne totalise pas 100 %.");

        return warnings;
    }

    private Match RequireMatch(Guid matchId) =>
        _matches.GetById(matchId) ?? throw new KeyNotFoundException("Match introuvable.");

    private static void RequirePlayedOrLive(Match match)
    {
        if (match.Status is not (MatchStatus.Live or MatchStatus.Finished))
            throw new MatchValidationException("Les statistiques ne peuvent être saisies que pour un match en cours ou terminé.");
    }
}
