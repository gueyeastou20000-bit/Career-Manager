using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// F6 — Données du terrain tactique (formations, actions, événements localisés).
/// </summary>
internal static class MatchAnalysisTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        using var fx = new MatchTestFixture();
        var matchService = new MatchService(fx.Matches, fx.References, fx.Ratings);
        var events = new MatchEventService(fx.Matches, fx.Events, fx.Performances, fx.Players, matchService);
        var stats = new MatchStatisticsService(fx.Matches, fx.Performances, fx.Players, fx.References);
        var service = new MatchAnalysisService(matchService, fx.Performances, fx.PitchEvents, events, stats, fx.Players);

        var match = matchService.Create(fx.NewMatch(MatchStatus.Finished, 1, 0));
        var gk = stats.SavePlayerPerformance(new MatchPerformance { MatchId = match.Id, PlayerId = fx.HomePlayer2.Id, TeamSide = TeamSide.Home, IsStarter = true, Position = "GK", ShirtNumber = 1, MinutesPlayed = 90 });
        var striker = stats.SavePlayerPerformance(new MatchPerformance { MatchId = match.Id, PlayerId = fx.HomePlayer.Id, TeamSide = TeamSide.Home, IsStarter = true, Position = "ST", ShirtNumber = 9, MinutesPlayed = 90, Shots = 1, ShotsOnTarget = 1, Goals = 1 });
        var defender = stats.SavePlayerPerformance(new MatchPerformance { MatchId = match.Id, PlayerId = fx.AwayPlayer.Id, TeamSide = TeamSide.Away, IsStarter = true, Position = "CB", ShirtNumber = 4, MinutesPlayed = 90, FormationX = 20, FormationY = 40 });

        check("[Terrain] Emplacements d'une formation : gardien + 10 joueurs", () =>
        {
            var slots = FormationLayout.Slots("4-3-3");
            True(slots.Count == 11 && slots[0] == (6, 50) && slots.Count(s => s.X == 24) == 4, "Emplacements 4-3-3 incorrects.");
            True(FormationLayout.Slots("invalide").Count == 11, "Formation par défaut absente.");
        });

        check("[Terrain] Joueurs positionnés dans leur moitié, extérieur en miroir", () =>
        {
            var data = service.GetPitchData(match.Id) ?? throw new Exception("Données absentes.");
            var gkPos = data.Players.Single(p => p.PerformanceId == gk.Id);
            var away = data.Players.Single(p => p.PerformanceId == defender.Id);
            True(gkPos.X == 3 && gkPos.Y == 50, $"Gardien mal placé : {gkPos.X},{gkPos.Y}.");
            True(data.Players.Where(p => p.Side == TeamSide.Home).All(p => p.X <= 50), "Domicile hors de sa moitié.");
            True(away.X == 90 && away.Y == 60 && away.Label == "4", $"Position enregistrée extérieure mal convertie : {away.X},{away.Y}.");
        });

        check("[Terrain] Actions : enregistrement, miroir et validations", () =>
        {
            service.RecordAction(new PitchEvent { MatchPerformanceId = striker.Id, Type = EventType.Shot, StartX = 88, StartY = 45, EndX = 100, EndY = 50, Minute = 30, IsSuccessful = true, ExpectedGoals = 0.35 });
            service.RecordAction(new PitchEvent { MatchPerformanceId = defender.Id, Type = EventType.Interception, StartX = 25, StartY = 30, EndX = 25, EndY = 30 });
            var data = service.GetPitchData(match.Id)!;
            var shot = data.Actions.Single(a => a.Source.Type == EventType.Shot);
            var interception = data.Actions.Single(a => a.Source.Type == EventType.Interception);
            True(shot.StartX == 88 && interception.StartX == 75 && interception.StartY == 70, "Conversion des coordonnées incorrecte.");
            True(shot.Description.Contains("xG 0") && shot.PlayerName == fx.HomePlayer.FullName, "Description de l'action incorrecte.");

            Throws<MatchValidationException>(() => service.RecordAction(new PitchEvent { MatchPerformanceId = striker.Id, Type = EventType.KeyPass, StartX = 50, StartY = 50, EndX = 80, EndY = 50, ExpectedGoals = 0.2 }), "xG sur une passe accepté.");
            Throws<MatchValidationException>(() => service.RecordAction(new PitchEvent { MatchPerformanceId = striker.Id, Type = EventType.Shot, StartX = 120, StartY = 50, EndX = 100, EndY = 50 }), "Coordonnée hors terrain acceptée.");
            Throws<MatchValidationException>(() => service.RecordAction(new PitchEvent { MatchPerformanceId = Guid.NewGuid(), Type = EventType.Shot }), "Action sans performance acceptée.");
        });

        check("[Terrain] Événement localisé et position de formation modifiable", () =>
        {
            events.Record(new MatchEvent { MatchId = match.Id, Type = MatchEventType.Goal, Side = TeamSide.Home, PlayerId = fx.HomePlayer.Id, Minute = 30, PitchX = 92, PitchY = 48 });
            service.SetFormationPosition(striker.Id, 90, 50);
            var data = service.GetPitchData(match.Id)!;
            True(data.Events.Single().X == 92, "Événement localisé absent.");
            True(data.Players.Single(p => p.PerformanceId == striker.Id).X == 45, "Position de formation non appliquée.");
            Throws<MatchValidationException>(() => service.SetFormationPosition(striker.Id, 101, 50), "Position hors bornes acceptée.");
        });
    }
}
