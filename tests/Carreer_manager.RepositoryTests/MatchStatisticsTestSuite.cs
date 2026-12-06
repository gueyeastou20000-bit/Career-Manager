using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// F4 — Statistiques collectives et individuelles, normalisation sur 90 minutes.
/// </summary>
internal static class MatchStatisticsTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        using var fx = new MatchTestFixture();
        var matchService = new MatchService(fx.Matches, fx.References, fx.Ratings);
        var service = new MatchStatisticsService(fx.Matches, fx.Performances, fx.Players, fx.References);
        var match = matchService.Create(fx.NewMatch(MatchStatus.Finished, 2, 1));

        MatchPerformance Perf(Guid player, TeamSide side, int minutes) => new()
        {
            MatchId = match.Id, PlayerId = player, TeamSide = side, MinutesPlayed = minutes, IsStarter = true, Position = "st"
        };

        check("[Stats] Statistiques collectives : enregistrement et comparaison", () =>
        {
            service.SaveTeamStatistics(match.Id,
                new MatchTeamStats { PossessionPct = 60, Shots = 14, ShotsOnTarget = 6, Corners = 7, Fouls = 9, PassesCompleted = 450, PassesAttempted = 520, DuelsWon = 48 },
                new MatchTeamStats { PossessionPct = 40, Shots = 8, ShotsOnTarget = 3, Corners = 2, Fouls = 13, PassesCompleted = 280, PassesAttempted = 360, DuelsWon = 41 });
            var stats = service.GetTeamStatistics(match.Id);
            var possession = stats.Rows.Single(r => r.Label == "Possession");
            var accuracy = stats.Rows.Single(r => r.Label == "Précision des passes");
            True(possession.HomePercent == 60 && possession.HomeText == "60 %", "Possession incorrecte.");
            True(accuracy.Home == 86.5 && accuracy.Away == 77.8, $"Précision des passes incorrecte : {accuracy.Home}/{accuracy.Away}.");
        });

        check("[Stats] Statistiques collectives incohérentes refusées", () =>
        {
            Throws<MatchValidationException>(() => service.SaveTeamStatistics(match.Id,
                new MatchTeamStats { PossessionPct = 70 }, new MatchTeamStats { PossessionPct = 40 }), "Possession à 110 % acceptée.");
            Throws<MatchValidationException>(() => service.SaveTeamStatistics(match.Id,
                new MatchTeamStats { Shots = 3, ShotsOnTarget = 5 }, null), "Plus de tirs cadrés que de tirs accepté.");
        });

        check("[Stats] Performance individuelle : date et adversaire dérivés du match, mise à jour sans doublon", () =>
        {
            var p = Perf(fx.HomePlayer.Id, TeamSide.Home, 90);
            p.Goals = 1; p.Shots = 3; p.ShotsOnTarget = 2; p.PassesCompleted = 30; p.PassesAttempted = 36; p.ExpectedGoals = 0.8;
            service.SavePlayerPerformance(p);

            var again = Perf(fx.HomePlayer.Id, TeamSide.Home, 85);
            again.Goals = 2; again.Shots = 4; again.ShotsOnTarget = 3;
            service.SavePlayerPerformance(again);

            var lines = service.GetPlayerStatistics(match.Id);
            var line = lines.Single(l => l.Performance.PlayerId == fx.HomePlayer.Id);
            True(lines.Count == 1 && line.Performance.Goals == 2 && line.Performance.MinutesPlayed == 85, "Mise à jour incorrecte.");
            True(line.Performance.Opponent == "AS Extérieur" && line.Performance.MatchDate == new DateOnly(2025, 9, 14)
                 && line.Performance.Position == "ST" && line.PlayerName == fx.HomePlayer.FullName, "Données dérivées incorrectes.");
            True(service.GetPlayerPerformances(fx.HomePlayer.Id).Count == 1, "Consultation par joueur incorrecte.");
        });

        check("[Stats] Performance incohérente refusée", () =>
        {
            var p = Perf(fx.AwayPlayer.Id, TeamSide.Away, 0);
            p.Goals = 1;
            Throws<MatchValidationException>(() => service.SavePlayerPerformance(p), "Statistiques sans temps de jeu acceptées.");
            var q = Perf(fx.AwayPlayer.Id, TeamSide.Away, 90);
            q.PassesCompleted = 40; q.PassesAttempted = 30;
            Throws<MatchValidationException>(() => service.SavePlayerPerformance(q), "Passes réussies > tentées accepté.");
            var r = Perf(fx.AwayPlayer.Id, TeamSide.Away, 140);
            Throws<MatchValidationException>(() => service.SavePlayerPerformance(r), "140 minutes acceptées.");
            var s = Perf(Guid.NewGuid(), TeamSide.Away, 90);
            Throws<MatchValidationException>(() => service.SavePlayerPerformance(s), "Joueur inexistant accepté.");
        });

        check("[Stats] Avertissement si les buts des joueurs dépassent le score", () =>
        {
            var p = Perf(fx.AwayPlayer.Id, TeamSide.Away, 90);
            p.Goals = 2; p.Shots = 2; p.ShotsOnTarget = 2;
            service.SavePlayerPerformance(p);
            True(service.GetConsistencyWarnings(match.Id).Any(w => w.StartsWith("Extérieur")), "Incohérence buts/score non signalée.");
        });

        check("[Stats] Normalisation sur 90 minutes et cumul avec xG partiel", () =>
        {
            var totals = StatTotals.From(new[]
            {
                new MatchPerformance { MinutesPlayed = 45, Goals = 1, ExpectedGoals = 0.5, PassesCompleted = 20, PassesAttempted = 25 },
                new MatchPerformance { MinutesPlayed = 90, Goals = 0, ExpectedGoals = null, PassesCompleted = 40, PassesAttempted = 50 }
            });
            True(totals.Minutes == 135 && totals.Goals == 1 && totals.PassAccuracyPct == 80.0, "Cumul incorrect.");
            True(totals.Per90.Goals == 0.67, $"Buts /90 incorrects : {totals.Per90.Goals}.");
            True(totals.Per90.ExpectedGoals == 1.0, "xG /90 doit utiliser uniquement les minutes où le xG est connu.");
            True(totals.Per90.DistanceKm is null && !totals.Per90.IsReliable, "Distance indisponible ou fiabilité incorrecte.");
            True(Per90Stats.Normalize(2, 0) == 0 && Per90Stats.Normalize(null, 90) is null, "Cas limites incorrects.");
        });
    }
}
