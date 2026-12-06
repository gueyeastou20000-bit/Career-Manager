using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// F5 — Évaluation et notation des joueurs.
/// </summary>
internal static class PlayerRatingTestSuite
{
    private sealed class FixedEvaluatorProvider : IMatchEvaluatorProvider
    {
        public MatchEvaluator? Current { get; set; }
        public MatchEvaluator? GetCurrentEvaluator() => Current;
    }

    public static void Run(Action<string, Action> check)
    {
        using var fx = new MatchTestFixture();
        var matchService = new MatchService(fx.Matches, fx.References, fx.Ratings);
        var stats = new MatchStatisticsService(fx.Matches, fx.Performances, fx.Players, fx.References);
        var identity = new FixedEvaluatorProvider();
        var service = new PlayerRatingService(fx.Matches, fx.Performances, fx.Ratings, fx.Players, identity);

        var match = matchService.Create(fx.NewMatch(MatchStatus.Finished, 1, 0));
        stats.SavePlayerPerformance(new MatchPerformance { MatchId = match.Id, PlayerId = fx.HomePlayer.Id, TeamSide = TeamSide.Home, MinutesPlayed = 90 });

        PlayerMatchRating Draft(double t = 8, double tac = 7, double p = 6, double m = 7.5, double c = 7) => new()
        {
            MatchId = match.Id, PlayerId = fx.HomePlayer.Id, Technical = t, Tactical = tac, Physical = p, Mental = m, Collective = c,
            Comment = "Très bon match", Observations = "Pressing efficace",
            AuthorId = Guid.NewGuid(), AuthorRole = UserRole.SystemAdmin // doivent être ignorés
        };

        check("[Notes] Sans utilisateur authentifié, l'évaluation est refusée", () =>
        {
            identity.Current = null;
            Throws<MatchValidationException>(() => service.Rate(Draft()), "Évaluation anonyme acceptée.");
        });

        check("[Notes] Note globale calculée, auteur et date issus de l'identité", () =>
        {
            identity.Current = new MatchEvaluator(fx.AnalystId, UserRole.VideoAnalyst, "Analyste Test");
            var rating = service.Rate(Draft());
            True(rating.Overall == 7.1 && rating.OverallMethod == RatingMethod.WeightedAverage, $"Note globale incorrecte : {rating.Overall}.");
            True(rating.AuthorId == fx.AnalystId && rating.AuthorRole == UserRole.VideoAnalyst, "L'auteur fourni par l'appelant n'a pas été ignoré.");
            var saved = fx.Ratings.GetById(rating.Id)!;
            True(saved.EvaluatedAt == rating.EvaluatedAt && saved.Comment == "Très bon match", "Évaluation non persistée.");
        });

        check("[Notes] Note globale manuelle conservée", () =>
        {
            var draft = Draft();
            draft.OverallMethod = RatingMethod.Manual;
            draft.Overall = 8.5;
            True(service.Rate(draft).Overall == 8.5, "Note manuelle écrasée.");
        });

        check("[Notes] Révision : historique conservé, seule la dernière version est actuelle", () =>
        {
            var first = service.Rate(Draft(t: 5));
            var revised = service.Revise(first.Id, Draft(t: 9));
            var views = service.GetMatchRatings(match.Id);
            True(views.Single(v => v.Rating.Id == first.Id).IsCurrent == false
                 && views.Single(v => v.Rating.Id == revised.Id).IsCurrent
                 && revised.SupersedesRatingId == first.Id, "Chaîne de révision incorrecte.");
            Throws<MatchValidationException>(() => service.Revise(first.Id, Draft()), "Double révision de la même version acceptée.");
            True(service.GetPlayerHistory(fx.HomePlayer.Id).Count == views.Count, "Historique du joueur incomplet.");
        });

        check("[Notes] Synthèse : moyenne des seules évaluations actuelles", () =>
        {
            var summary = service.GetMatchSummary(match.Id).Single();
            var current = service.GetMatchRatings(match.Id).Where(v => v.IsCurrent).ToList();
            True(summary.EvaluationCount == current.Count
                 && summary.AverageOverall == Math.Round(current.Average(v => v.Rating.Overall), 1), "Synthèse incorrecte.");
        });

        check("[Notes] Refus : bornes, pas de 0,5, rôle, match non terminé, joueur absent, autre auteur", () =>
        {
            Throws<MatchValidationException>(() => service.Rate(Draft(t: 11)), "Note > 10 acceptée.");
            Throws<MatchValidationException>(() => service.Rate(Draft(t: 7.3)), "Note hors pas de 0,5 acceptée.");

            var noPerf = Draft();
            noPerf.PlayerId = fx.AwayPlayer.Id;
            Throws<MatchValidationException>(() => service.Rate(noPerf), "Joueur absent du match évalué.");

            var scheduled = matchService.Create(fx.NewMatch(MatchStatus.Scheduled, null, null));
            var early = Draft();
            early.MatchId = scheduled.Id;
            Throws<MatchValidationException>(() => service.Rate(early), "Match non terminé évalué.");

            var original = service.GetMatchRatings(match.Id).First(v => v.IsCurrent).Rating;
            identity.Current = new MatchEvaluator(Guid.NewGuid(), UserRole.Scout, "Autre scout");
            Throws<MatchValidationException>(() => service.Revise(original.Id, Draft()), "Révision par un autre auteur acceptée.");
            Throws<MatchValidationException>(() => service.Rate(Draft()), "Auteur inexistant en base accepté.");

            identity.Current = new MatchEvaluator(fx.AnalystId, UserRole.Player, "Joueur");
            Throws<MatchValidationException>(() => service.Rate(Draft()), "Rôle Joueur autorisé à évaluer.");
        });

        check("[Notes] Objectif et subjectif séparés : une évaluation ne modifie pas les statistiques", () =>
        {
            var perf = fx.Performances.GetByMatchAndPlayer(match.Id, fx.HomePlayer.Id)!;
            True(perf.Goals == 0 && perf.MinutesPlayed == 90, "Les statistiques objectives ont été modifiées.");
        });
    }
}
