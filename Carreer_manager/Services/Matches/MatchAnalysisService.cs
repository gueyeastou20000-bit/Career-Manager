using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Prépare les données du terrain tactique et enregistre les actions spatiales.
/// </summary>
public sealed class MatchAnalysisService : IMatchAnalysisService
{
    private readonly IMatchService _matches;
    private readonly IMatchPerformanceRepository _performances;
    private readonly IPitchEventRepository _pitchEvents;
    private readonly IMatchEventService _events;
    private readonly IMatchStatisticsService _statistics;
    private readonly IPlayerRepository _players;

    public MatchAnalysisService(
        IMatchService matches,
        IMatchPerformanceRepository performances,
        IPitchEventRepository pitchEvents,
        IMatchEventService events,
        IMatchStatisticsService statistics,
        IPlayerRepository players)
    {
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _performances = performances ?? throw new ArgumentNullException(nameof(performances));
        _pitchEvents = pitchEvents ?? throw new ArgumentNullException(nameof(pitchEvents));
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _statistics = statistics ?? throw new ArgumentNullException(nameof(statistics));
        _players = players ?? throw new ArgumentNullException(nameof(players));
    }

    public MatchPitchData? GetPitchData(Guid matchId)
    {
        var overview = _matches.GetOverview(matchId);
        if (overview is null) return null;

        var performances = _performances.GetByMatchId(matchId);
        var names = performances.ToDictionary(
            p => p.Id,
            p => _players.GetById(p.PlayerId)?.FullName ?? "Joueur supprimé");

        var players = new List<PitchPlayer>();
        foreach (var side in new[] { TeamSide.Home, TeamSide.Away })
        {
            var sidePerformances = performances.Where(p => p.TeamSide == side).ToList();
            string formation = side == TeamSide.Home ? overview.Match.HomeFormation : overview.Match.AwayFormation;
            var positions = FormationLayout.Assign(sidePerformances, formation);
            foreach (var p in sidePerformances.Where(p => positions.ContainsKey(p.Id)))
            {
                var (x, y) = positions[p.Id];
                // Chaque équipe occupe sa moitié de terrain pour l'affichage des formations.
                var (dx, dy) = ToDisplay(side, x / 2, y);
                players.Add(new PitchPlayer(p.Id, p.PlayerId, names[p.Id], side, p.ShirtNumber, p.Position, dx, dy));
            }
        }

        var bySide = performances.ToDictionary(p => p.Id, p => p.TeamSide ?? TeamSide.Home);
        var actions = _pitchEvents.GetByMatchId(matchId)
            .Select(a =>
            {
                var side = bySide.GetValueOrDefault(a.MatchPerformanceId, TeamSide.Home);
                var (sx, sy) = ToDisplay(side, a.StartX, a.StartY);
                var (ex, ey) = ToDisplay(side, a.EndX, a.EndY);
                return new PitchAction(a, side, names.GetValueOrDefault(a.MatchPerformanceId, "?"), sx, sy, ex, ey);
            })
            .ToList();

        var markers = _events.GetTimeline(matchId)
            .Where(e => e.Event.PitchX.HasValue && e.Event.PitchY.HasValue)
            .Select(e =>
            {
                var (x, y) = ToDisplay(e.Event.Side ?? TeamSide.Home, e.Event.PitchX!.Value, e.Event.PitchY!.Value);
                return new PitchEventMarker(e, x, y);
            })
            .ToList();

        return new MatchPitchData(overview, players, actions, markers, _statistics.GetTeamStatistics(matchId));
    }

    public PitchEvent RecordAction(PitchEvent action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var errors = new List<string>();
        if (!Enum.IsDefined(action.Type)) errors.Add("Type d'action inconnu.");
        foreach (var v in new[] { action.StartX, action.StartY, action.EndX, action.EndY })
        {
            if (double.IsNaN(v) || v is < 0 or > 100)
            {
                errors.Add("Les coordonnées doivent être comprises entre 0 et 100.");
                break;
            }
        }
        if (action.Minute is < 0 or > PerformanceRules.MaxMinutes) errors.Add("Minute invalide.");
        if (action.VideoTimestampSec < 0) errors.Add("L'horodatage vidéo ne peut pas être négatif.");
        if (action.ExpectedGoals.HasValue && action.Type != EventType.Shot) errors.Add("Le xG ne s'applique qu'aux tirs.");
        if (action.ExpectedGoals is < 0 or > 1) errors.Add("Le xG d'un tir doit être compris entre 0 et 1.");

        var performance = _performances.GetById(action.MatchPerformanceId);
        if (performance?.MatchId is null) errors.Add("L'action doit être rattachée à la performance d'un joueur dans un match.");
        else if (performance.MinutesPlayed == 0) errors.Add("Le joueur n'a pas joué dans ce match.");

        MatchValidationException.ThrowIfAny(errors);
        _pitchEvents.Add(action);
        return action;
    }

    public void DeleteAction(Guid actionId)
    {
        if (!_pitchEvents.Delete(actionId))
            throw new KeyNotFoundException("Action introuvable.");
    }

    public void SetFormationPosition(Guid performanceId, double x, double y)
    {
        if (x is < 0 or > 100 || y is < 0 or > 100)
            throw new MatchValidationException("La position doit être comprise entre 0 et 100.");
        var performance = _performances.GetById(performanceId) ?? throw new KeyNotFoundException("Performance introuvable.");
        performance.FormationX = Math.Round(x, 1);
        performance.FormationY = Math.Round(y, 1);
        _performances.Update(performance);
    }

    /// <summary>Repère équipe (attaque vers 100) vers repère affiché (domicile attaque à droite).</summary>
    public static (double X, double Y) ToDisplay(TeamSide side, double x, double y) =>
        side == TeamSide.Home ? (x, y) : (100 - x, 100 - y);
}
