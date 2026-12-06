using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Enregistrement des événements d'un match avec contrôle de cohérence.
/// Les joueurs sont obtenus exclusivement via <see cref="IPlayerRepository"/>.
/// </summary>
public sealed class MatchEventService : IMatchEventService
{
    private readonly IMatchRepository _matches;
    private readonly IMatchEventRepository _events;
    private readonly IMatchPerformanceRepository _performances;
    private readonly IPlayerRepository _players;
    private readonly IMatchService _matchService;

    public MatchEventService(
        IMatchRepository matches,
        IMatchEventRepository events,
        IMatchPerformanceRepository performances,
        IPlayerRepository players,
        IMatchService matchService)
    {
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _performances = performances ?? throw new ArgumentNullException(nameof(performances));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _matchService = matchService ?? throw new ArgumentNullException(nameof(matchService));
    }

    public IReadOnlyList<MatchTimelineEntry> GetTimeline(Guid matchId)
    {
        var overview = _matchService.GetOverview(matchId);
        var names = new Dictionary<Guid, string?>();

        string? Name(Guid? id)
        {
            if (!id.HasValue) return null;
            if (!names.TryGetValue(id.Value, out var name))
            {
                name = _players.GetById(id.Value)?.FullName ?? "Joueur supprimé";
                names[id.Value] = name;
            }
            return name;
        }

        return _events.GetByMatchId(matchId)
            .Select(e => new MatchTimelineEntry(
                e,
                e.Side.HasValue ? overview?.GetTeamName(e.Side.Value) : null,
                Name(e.PlayerId),
                Name(e.RelatedPlayerId)))
            .ToList();
    }

    public IReadOnlyList<Player> GetSelectablePlayers(Guid matchId, TeamSide side)
    {
        var match = _matches.GetById(matchId) ?? throw new KeyNotFoundException("Match introuvable.");
        var players = _players.GetByClubId(match.GetClubId(side)).ToDictionary(p => p.Id);

        foreach (var perf in _performances.GetByMatchId(matchId).Where(p => p.TeamSide == side))
        {
            if (!players.ContainsKey(perf.PlayerId) && _players.GetById(perf.PlayerId) is { } player)
                players[player.Id] = player;
        }

        return players.Values.OrderBy(p => p.FullName, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public (int Home, int Away) GetScoreFromEvents(Guid matchId)
    {
        var sides = _events.GetByMatchId(matchId).Select(MatchEventRules.ScoringSide).ToList();
        return (sides.Count(s => s == TeamSide.Home), sides.Count(s => s == TeamSide.Away));
    }

    public IReadOnlyList<string> GetConsistencyWarnings(Guid matchId)
    {
        var warnings = new List<string>();
        var match = _matches.GetById(matchId);
        if (match is null || !match.HomeScore.HasValue || !match.AwayScore.HasValue)
            return warnings;

        var (home, away) = GetScoreFromEvents(matchId);
        bool anyGoalEvent = home + away > 0;
        if (anyGoalEvent && (home != match.HomeScore || away != match.AwayScore))
            warnings.Add($"Les buts enregistrés ({home} - {away}) ne correspondent pas au score officiel ({match.HomeScore} - {match.AwayScore}).");

        return warnings;
    }

    public MatchEvent Record(MatchEvent matchEvent)
    {
        ArgumentNullException.ThrowIfNull(matchEvent);
        matchEvent.Sequence = 0;
        matchEvent.CreatedAt = DateTimeOffset.UtcNow;
        Validate(matchEvent);
        _events.Add(matchEvent);
        return matchEvent;
    }

    public void Update(MatchEvent matchEvent)
    {
        ArgumentNullException.ThrowIfNull(matchEvent);
        var existing = _events.GetById(matchEvent.Id) ?? throw new KeyNotFoundException("Événement introuvable.");
        if (existing.MatchId != matchEvent.MatchId)
            throw new MatchValidationException("Un événement ne peut pas changer de match.");

        matchEvent.Sequence = existing.Sequence;
        Validate(matchEvent);
        _events.Update(matchEvent);
    }

    public void Delete(Guid eventId)
    {
        if (!_events.Delete(eventId))
            throw new KeyNotFoundException("Événement introuvable.");
    }

    private void Validate(MatchEvent e)
    {
        e.Description = e.Description?.Trim() ?? string.Empty;
        var errors = MatchEventRules.Validate(e);

        var match = _matches.GetById(e.MatchId);
        if (match is null)
        {
            errors.Add("Le match n'existe pas.");
            MatchValidationException.ThrowIfAny(errors);
            return;
        }

        if (match.Status is not (MatchStatus.Live or MatchStatus.Finished))
            errors.Add("Les événements ne peuvent être enregistrés que pour un match en cours ou terminé.");

        foreach (var id in new[] { e.PlayerId, e.RelatedPlayerId }.Where(i => i.HasValue).Select(i => i!.Value))
        {
            var player = _players.GetById(id);
            if (player is null)
            {
                errors.Add("Un joueur sélectionné n'existe pas.");
                continue;
            }

            var perf = _performances.GetByMatchAndPlayer(e.MatchId, id);
            if (e.Side.HasValue && perf?.TeamSide is { } playedFor && playedFor != e.Side)
                errors.Add($"{player.FullName} a joué pour l'autre équipe dans ce match.");
        }

        if (errors.Count == 0)
            errors.AddRange(MatchEventRules.ValidateAgainstTimeline(e, _events.GetByMatchId(e.MatchId)));

        MatchValidationException.ThrowIfAny(errors);
    }
}
