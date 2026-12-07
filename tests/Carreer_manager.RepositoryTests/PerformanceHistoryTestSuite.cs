using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// F7 — Historique des performances, évolution, comparaison et statistiques de saison.
/// </summary>
internal static class PerformanceHistoryTestSuite
{
    private sealed class FixedEvaluator(Guid userId) : IMatchEvaluatorProvider
    {
        public MatchEvaluator? GetCurrentEvaluator() => new(userId, UserRole.VideoAnalyst, "Analyste Test");
    }

    public static void Run(Action<string, Action> check)
    {
        using var fx = new MatchTestFixture();
        var matchService = new MatchService(fx.Matches, fx.References, fx.Ratings);
        var stats = new MatchStatisticsService(fx.Matches, fx.Performances, fx.Players, fx.References);
        var ratings = new PlayerRatingService(fx.Matches, fx.Performances, fx.Ratings, fx.Players, new FixedEvaluator(fx.AnalystId));
        var service = new PerformanceHistoryService(matchService, fx.Performances, ratings, fx.Players, fx.SeasonStats);

        // Saison 2024/2025 : un match. Saison 2025/2026 : deux matchs terminés + un match en cours.
        var m1 = matchService.Create(fx.NewMatch(season: "2024/2025", kickoff: new DateTimeOffset(2025, 3, 1, 15, 0, 0, TimeSpan.Zero), homeScore: 1, awayScore: 1));
        var m2 = matchService.Create(fx.NewMatch(kickoff: new DateTimeOffset(2025, 9, 14, 15, 0, 0, TimeSpan.Zero), homeScore: 2, awayScore: 1));
        var m3 = matchService.Create(fx.NewMatch(kickoff: new DateTimeOffset(2025, 9, 21, 15, 0, 0, TimeSpan.Zero), homeScore: 0, awayScore: 3));
        var live = matchService.Create(fx.NewMatch(MatchStatus.Live, 0, 0, kickoff: new DateTimeOffset(2025, 10, 1, 15, 0, 0, TimeSpan.Zero)));

        Save(m1.Id, minutes: 90, goals: 0, xg: 0.3, passes: (20, 25));
        Save(m2.Id, minutes: 90, goals: 2, xg: 1.1, passes: (30, 40));
        Save(m3.Id, minutes: 45, goals: 0, xg: null, passes: (10, 10));
        Save(live.Id, minutes: 20, goals: 0, xg: null, passes: (5, 5));
        fx.Performances.Add(new MatchPerformance { PlayerId = fx.HomePlayer.Id, MatchDate = new DateOnly(2024, 5, 1), Opponent = "Ancien club", MinutesPlayed = 60, Goals = 1 });

        ratings.Rate(new PlayerMatchRating { MatchId = m2.Id, PlayerId = fx.HomePlayer.Id, Technical = 8, Tactical = 8, Physical = 8, Mental = 8, Collective = 8 });
        var first = ratings.Rate(new PlayerMatchRating { MatchId = m3.Id, PlayerId = fx.HomePlayer.Id, Technical = 4, Tactical = 4, Physical = 4, Mental = 4, Collective = 4 });
        ratings.Revise(first.Id, new PlayerMatchRating { Technical = 6, Tactical = 6, Physical = 6, Mental = 6, Collective = 6 });

        check("[Historique] Match par match : matchs terminés et historiques, ordre chronologique", () =>
        {
            var history = service.GetHistory(fx.HomePlayer.Id);
            True(history.Entries.Count == 4, $"4 lignes attendues, {history.Entries.Count} obtenues.");
            True(history.Entries[0].MatchId is null && history.Entries[0].OpponentName == "Ancien club", "Performance historique absente ou mal ordonnée.");
            True(history.Entries.All(e => e.MatchId != live.Id), "Match non terminé pris en compte.");
            var e2 = history.Entries.Single(e => e.MatchId == m2.Id);
            True(e2.Result == "V 2-1" && e2.OpponentName == "AS Extérieur" && e2.Side == TeamSide.Home, "Résultat ou adversaire incorrect.");
            True(history.Totals.Goals == 3 && history.Totals.Minutes == 285, "Totaux incorrects.");
        });

        check("[Historique] Notes séparées des stats ; seule la révision actuelle compte", () =>
        {
            var history = service.GetHistory(fx.HomePlayer.Id, "2025/2026");
            True(history.Entries.Count == 2, "Filtre par saison incorrect.");
            True(history.Entries.Single(e => e.MatchId == m3.Id).AverageRating == 6, "La note remplacée est prise en compte.");
            True(history.AverageRating == 7 && history.RatedMatches == 2, $"Moyenne attendue 7, obtenue {history.AverageRating}.");
            True(service.GetHistory(fx.HomePlayer.Id, "2024/2025").AverageRating is null, "Note inventée pour une saison non évaluée.");
        });

        check("[Historique] Saisons et synthèses par saison", () =>
        {
            var seasons = service.GetPlayerSeasons(fx.HomePlayer.Id);
            True(seasons.SequenceEqual(new[] { "2025/2026", "2024/2025" }), "Saisons incorrectes.");
            var summaries = service.GetSeasonSummaries(fx.HomePlayer.Id);
            True(summaries.Count == 2 && summaries[0].Totals.Goals == 2 && summaries[0].Competitions.Single() == "Ligue Test", "Synthèse de saison incorrecte.");
        });

        check("[Historique] Courbe d'évolution : valeurs indisponibles et moyenne mobile", () =>
        {
            var xg = service.GetSeries(fx.HomePlayer.Id, PerformanceMetric.ExpectedGoals, "2025/2026");
            True(xg.Points.Count == 2 && xg.Points[1].Value is null && xg.Points[1].MovingAverage is null, "xG indisponible traité comme 0.");
            var goals = service.GetSeries(fx.HomePlayer.Id, PerformanceMetric.Goals);
            True(goals.Points.Select(p => p.MovingAverage).SequenceEqual(new double?[] { 1, 0.5, 1, 0.67 }), "Moyenne mobile incorrecte.");
            True(service.GetSeries(fx.HomePlayer.Id, PerformanceMetric.Rating).Average == 7, "Moyenne de la courbe de notes incorrecte.");
        });

        check("[Historique] Comparaison par 90 minutes", () =>
        {
            stats.SavePlayerPerformance(new MatchPerformance { MatchId = m2.Id, PlayerId = fx.HomePlayer2.Id, TeamSide = TeamSide.Home, IsStarter = false, Position = "CM", MinutesPlayed = 30, Assists = 1 });
            var rows = service.Compare(new[] { fx.HomePlayer.Id, fx.HomePlayer2.Id, Guid.NewGuid() }, "2025/2026");
            True(rows.Count == 2, "Joueur inconnu non ignoré.");
            var a = rows[0];
            True(a.Per90.Goals == 1.33 && a.Per90.ExpectedGoals == 1.1 && a.Per90.IsReliable == false, $"Valeurs /90 incorrectes : {a.Per90.Goals} / {a.Per90.ExpectedGoals}.");
            True(rows[1].Per90.Assists == 3 && rows[1].AverageRating is null, "Comparaison du second joueur incorrecte.");
        });

        check("[Historique] Recalcul des statistiques de saison (idempotent)", () =>
        {
            service.RefreshSeasonStats(fx.HomePlayer.Id);
            var rows = service.RefreshSeasonStats(fx.HomePlayer.Id);
            var stored = fx.SeasonStats.GetByPlayerId(fx.HomePlayer.Id);
            True(rows.Count == 2 && stored.Count == 2, $"2 lignes attendues, {stored.Count} enregistrées.");
            var current = fx.SeasonStats.Get(fx.HomePlayer.Id, "2025/2026", "Ligue Test")!;
            True(current.MatchesPlayed == 2 && current.MinutesPlayed == 135 && current.Goals == 2, "Agrégats incorrects.");
            True(current.PassCompletionRate == 80 && current.ExpectedGoals == 1.1, $"Taux de passes / xG incorrects : {current.PassCompletionRate} / {current.ExpectedGoals}.");
            Throws<KeyNotFoundException>(() => service.RefreshSeasonStats(Guid.NewGuid()), "Joueur inconnu accepté.");
        });

        void Save(Guid matchId, int minutes, int goals, double? xg, (int Completed, int Attempted) passes) =>
            stats.SavePlayerPerformance(new MatchPerformance
            {
                MatchId = matchId,
                PlayerId = fx.HomePlayer.Id,
                TeamSide = TeamSide.Home,
                IsStarter = true,
                Position = "ST",
                MinutesPlayed = minutes,
                Goals = goals,
                Shots = goals,
                ShotsOnTarget = goals,
                ExpectedGoals = xg,
                PassesCompleted = passes.Completed,
                PassesAttempted = passes.Attempted
            });
    }
}
