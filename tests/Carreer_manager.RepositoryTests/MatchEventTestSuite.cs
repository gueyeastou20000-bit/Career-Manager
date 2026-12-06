using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// F3 — Événements et chronologie des matchs.
/// </summary>
internal static class MatchEventTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        using var fx = new MatchTestFixture();
        var matchService = new MatchService(fx.Matches, fx.References, fx.Ratings);
        var service = new MatchEventService(fx.Matches, fx.Events, fx.Performances, fx.Players, matchService);

        var match = matchService.Create(fx.NewMatch(MatchStatus.Finished, 2, 1));
        var home = fx.HomePlayer;
        var home2 = fx.HomePlayer2;
        var away = fx.AwayPlayer;

        MatchEvent Ev(MatchEventType type, int minute, TeamSide? side = null, Guid? player = null, Guid? related = null, int added = 0) =>
            new() { MatchId = match.Id, Type = type, Minute = minute, AddedTime = added, Side = side, PlayerId = player, RelatedPlayerId = related };

        check("[Événements] Fil complet enregistré dans l'ordre chronologique avec noms", () =>
        {
            service.Record(Ev(MatchEventType.KickOff, 0));
            service.Record(Ev(MatchEventType.Goal, 23, TeamSide.Home, home.Id, home2.Id));
            service.Record(Ev(MatchEventType.YellowCard, 31, TeamSide.Away, away.Id));
            service.Record(Ev(MatchEventType.HalfTime, 45, added: 2));
            service.Record(Ev(MatchEventType.PenaltyGoal, 67, TeamSide.Away, away.Id));
            service.Record(Ev(MatchEventType.OwnGoal, 88, TeamSide.Away, away.Id));
            service.Record(Ev(MatchEventType.FullTime, 90, added: 4));

            var timeline = service.GetTimeline(match.Id);
            True(timeline.Count == 7 && timeline[0].Event.Type == MatchEventType.KickOff
                 && timeline[^1].Event.Type == MatchEventType.FullTime, "Ordre chronologique incorrect.");
            var goal = timeline.Single(t => t.Event.Type == MatchEventType.Goal);
            True(goal.PlayerName == home.FullName && goal.RelatedPlayerName == home2.FullName
                 && goal.TeamName == "FC Domicile", "Noms du buteur, passeur ou équipe incorrects.");
        });

        check("[Événements] Score reconstitué (CSC compté pour l'adversaire) et cohérence", () =>
        {
            var (h, a) = service.GetScoreFromEvents(match.Id);
            True(h == 2 && a == 1, $"Score reconstitué incorrect : {h}-{a}.");
            True(service.GetConsistencyWarnings(match.Id).Count == 0, "Avertissement inattendu.");
            matchService.ChangeStatus(match.Id, MatchStatus.Finished, 3, 1);
            True(service.GetConsistencyWarnings(match.Id).Count == 1, "Incohérence de score non signalée.");
            matchService.ChangeStatus(match.Id, MatchStatus.Finished, 2, 1);
        });

        check("[Événements] Règles : joueur obligatoire, événement neutre sans joueur, temps additionnel", () =>
        {
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.Goal, 10, TeamSide.Home)), "But sans buteur accepté.");
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.KickOff, 0, TeamSide.Home, home.Id)), "Coup d'envoi avec joueur accepté.");
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.BigChance, 30, TeamSide.Home, added: 2)), "Temps additionnel à la 30e accepté.");
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.Substitution, 60, TeamSide.Home, home.Id)), "Remplacement sans entrant accepté.");
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.Goal, 10, TeamSide.Home, Guid.NewGuid())), "Joueur inexistant accepté.");
        });

        check("[Événements] Chronologie : second jaune, expulsion, joueur sorti", () =>
        {
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.SecondYellowCard, 20, TeamSide.Away, away.Id)),
                "Second jaune avant le premier accepté.");
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.YellowCard, 50, TeamSide.Away, away.Id)),
                "Deuxième carton jaune simple accepté.");
            service.Record(Ev(MatchEventType.SecondYellowCard, 75, TeamSide.Away, away.Id));
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.Goal, 80, TeamSide.Away, away.Id)),
                "But d'un joueur expulsé accepté.");

            service.Record(Ev(MatchEventType.Substitution, 70, TeamSide.Home, home.Id, home2.Id));
            Throws<MatchValidationException>(() => service.Record(Ev(MatchEventType.BigChance, 85, TeamSide.Home, home.Id)),
                "Action d'un joueur remplacé acceptée.");
        });

        check("[Événements] Refusés pour un match programmé ; joueur du mauvais côté refusé", () =>
        {
            var scheduled = matchService.Create(fx.NewMatch(MatchStatus.Scheduled, null, null));
            Throws<MatchValidationException>(() => service.Record(new MatchEvent { MatchId = scheduled.Id, Type = MatchEventType.KickOff }),
                "Événement sur match programmé accepté.");

            var other = matchService.Create(fx.NewMatch());
            fx.Performances.Add(new MatchPerformance { MatchId = other.Id, PlayerId = away.Id, TeamSide = TeamSide.Away, MatchDate = new DateOnly(2025, 9, 14) });
            Throws<MatchValidationException>(() => service.Record(new MatchEvent { MatchId = other.Id, Type = MatchEventType.Goal, Side = TeamSide.Home, PlayerId = away.Id, Minute = 5 }),
                "Joueur attribué à la mauvaise équipe accepté.");
        });

        check("[Événements] Joueurs sélectionnables : effectif du club", () =>
        {
            var squad = service.GetSelectablePlayers(match.Id, TeamSide.Home);
            True(squad.Any(p => p.Id == home.Id) && squad.All(p => p.Id != away.Id), "Effectif domicile incorrect.");
        });
    }
}
