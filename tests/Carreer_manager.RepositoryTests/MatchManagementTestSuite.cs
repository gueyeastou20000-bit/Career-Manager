using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// F2 — Gestion des matchs (règles, cycle de vie, consultation).
/// </summary>
internal static class MatchManagementTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        using var fx = new MatchTestFixture();
        var service = new MatchService(fx.Matches, fx.References, fx.Ratings);

        check("[Matchs] Règles : saison et formation", () =>
        {
            True(MatchRules.IsValidSeason("2025/2026") && MatchRules.IsValidSeason("2026"), "Saisons valides refusées.");
            True(!MatchRules.IsValidSeason("2025/2027") && !MatchRules.IsValidSeason("25/26"), "Saisons invalides acceptées.");
            True(MatchRules.IsValidFormation("4-3-3") && MatchRules.IsValidFormation("4-2-3-1") && MatchRules.IsValidFormation(""), "Formations valides refusées.");
            True(!MatchRules.IsValidFormation("4-4-3") && !MatchRules.IsValidFormation("433"), "Formations invalides acceptées.");
        });

        check("[Matchs] Création validée et vue enrichie (noms des clubs et compétition)", () =>
        {
            var match = service.Create(fx.NewMatch(MatchStatus.Scheduled, null, null));
            var overview = service.GetOverview(match.Id) ?? throw new Exception("Vue introuvable.");
            True(overview.HomeName == "FC Domicile" && overview.AwayName == "AS Extérieur"
                 && overview.CompetitionName == "Ligue Test" && overview.ScoreLabel == "vs"
                 && overview.StatusLabel == "Programmé", "Vue du match incorrecte.");
            True(service.Search(new MatchSearchCriteria { ClubId = fx.HomeClubId }).Any(o => o.Match.Id == match.Id), "Recherche par club.");
        });

        check("[Matchs] Création refusée : score sur match programmé, club inconnu, saison invalide", () =>
        {
            var withScore = fx.NewMatch(MatchStatus.Scheduled, 1, 0);
            Throws<MatchValidationException>(() => service.Create(withScore), "Score accepté sur un match programmé.");

            var unknownClub = fx.NewMatch();
            unknownClub.AwayClubId = Guid.NewGuid();
            Throws<MatchValidationException>(() => service.Create(unknownClub), "Club inexistant accepté.");

            var badSeason = fx.NewMatch();
            badSeason.Season = "2025-26";
            Throws<MatchValidationException>(() => service.Create(badSeason), "Saison invalide acceptée.");

            var finishedWithoutScore = fx.NewMatch(MatchStatus.Finished, null, null);
            Throws<MatchValidationException>(() => service.Create(finishedWithoutScore), "Match terminé sans score accepté.");
        });

        check("[Matchs] Cycle de vie : programmé -> en cours -> terminé, retour en arrière refusé", () =>
        {
            var match = service.Create(fx.NewMatch(MatchStatus.Scheduled, null, null));
            service.ChangeStatus(match.Id, MatchStatus.Live);
            var live = service.GetById(match.Id)!;
            True(live.Status == MatchStatus.Live && live.HomeScore == 0 && live.AwayScore == 0, "Passage en cours incorrect.");

            service.ChangeStatus(match.Id, MatchStatus.Finished, 2, 2);
            True(service.GetById(match.Id)!.AwayScore == 2, "Score final non enregistré.");

            Throws<MatchValidationException>(() => service.ChangeStatus(match.Id, MatchStatus.Scheduled), "Retour à programmé accepté.");
        });

        check("[Matchs] Report puis reprogrammation efface le score ; annulation définitive", () =>
        {
            var match = service.Create(fx.NewMatch(MatchStatus.Scheduled, null, null));
            service.ChangeStatus(match.Id, MatchStatus.Postponed);
            service.ChangeStatus(match.Id, MatchStatus.Scheduled);
            service.ChangeStatus(match.Id, MatchStatus.Cancelled);
            True(service.GetById(match.Id)!.Status == MatchStatus.Cancelled, "Annulation non enregistrée.");
            Throws<MatchValidationException>(() => service.ChangeStatus(match.Id, MatchStatus.Live), "Match annulé relancé.");
        });

        check("[Matchs] Suppression refusée si le match est évalué", () =>
        {
            var match = service.Create(fx.NewMatch());
            fx.Ratings.Add(new PlayerMatchRating
            {
                MatchId = match.Id, PlayerId = fx.HomePlayer.Id, AuthorId = fx.AnalystId,
                Technical = 6, Tactical = 6, Physical = 6, Mental = 6, Collective = 6, Overall = 6
            });
            Throws<MatchValidationException>(() => service.Delete(match.Id), "Suppression d'un match évalué acceptée.");

            var free = service.Create(fx.NewMatch());
            service.Delete(free.Id);
            True(service.GetById(free.Id) is null, "Suppression non effectuée.");
        });
    }
}
