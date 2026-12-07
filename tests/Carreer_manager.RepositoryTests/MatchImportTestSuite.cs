using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.Data.Sqlite;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// F8 — Import CSV / JSON : validation préalable complète et écriture atomique.
/// </summary>
internal static class MatchImportTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        using var fx = new MatchTestFixture();
        var matchService = new MatchService(fx.Matches, fx.References, fx.Ratings);
        var writer = new SqliteMatchImportWriter(fx.Factory);
        var service = new MatchImportService(matchService, fx.Performances, fx.Events, fx.Players, writer);

        int MatchCount() => Convert.ToInt32(fx.Scalar("SELECT COUNT(*) FROM Matches;"));

        check("[Import] JSON complet : match, stats collectives, performances et événements", () =>
        {
            const string json = """
                { "matches": [ {
                    "competition": "Ligue Test", "season": "2025/2026", "round": "J3",
                    "homeClub": "FC Domicile", "awayClub": "AS Extérieur",
                    "kickoff": "2025-10-05T15:00:00+02:00", "stadium": "Stade Test",
                    "status": "Finished", "homeScore": 1, "awayScore": 0,
                    "homeFormation": "4-3-3", "awayFormation": "4-4-2",
                    "teamStats": [ { "side": "Home", "possession": 60, "shots": 10, "shotsOnTarget": 4 },
                                   { "side": "Away", "possession": 40, "shots": 3, "shotsOnTarget": 1 } ],
                    "performances": [
                      { "player": "Joueur Domicile", "side": "Home", "starter": true, "position": "st", "minutes": 90, "goals": 1, "shots": 3, "shotsOnTarget": 2, "expectedGoals": 0.8 },
                      { "player": "joueur extérieur", "side": "Away", "starter": true, "position": "CB", "minutes": 90, "tackles": 4 } ],
                    "events": [
                      { "minute": 90, "addedTime": 2, "type": "FullTime" },
                      { "minute": 0, "type": "KickOff" },
                      { "minute": 30, "type": "Goal", "side": "Home", "player": "Joueur Domicile", "pitchX": 91, "pitchY": 50 } ]
                } ] }
                """;
            var report = service.Import(json, MatchImportFormat.Json);
            True(report.IsValid && report.Imported, "Import refusé : " + string.Join(" | ", report.Errors));
            True(report.NewMatches == 1 && report.TeamStats == 2 && report.Performances == 2 && report.Events == 3, report.Summary);

            var match = fx.Matches.Search(new MatchSearchCriteria { Season = "2025/2026" }).Single(m => m.Round == "J3");
            var perf = fx.Performances.GetByMatchAndPlayer(match.Id, fx.HomePlayer.Id)!;
            True(perf.Position == "ST" && perf.Opponent == "AS Extérieur" && perf.ExpectedGoals == 0.8, "Performance mal importée.");
            var events = fx.Events.GetByMatchId(match.Id);
            True(events.Select(e => e.Type).SequenceEqual(new[] { MatchEventType.KickOff, MatchEventType.Goal, MatchEventType.FullTime }), "Événements mal ordonnés.");
            True(events.Select(e => e.Sequence).SequenceEqual(new[] { 1, 2, 3 }), "Séquences incorrectes.");
            True(fx.Matches.GetTeamStats(match.Id).Count == 2, "Statistiques collectives absentes.");
        });

        check("[Import] Une seule erreur bloque tout le fichier ; anomalies localisées", () =>
        {
            int before = MatchCount();
            const string json = """
                [ { "competition": "Ligue Test", "season": "2025/2026", "homeClub": "FC Domicile", "awayClub": "AS Extérieur",
                    "kickoff": "2025-11-01T15:00:00Z", "status": "Terminé", "homeScore": 0, "awayScore": 0 },
                  { "competition": "Ligue Inconnue", "season": "2025/2026", "homeClub": "FC Domicile", "awayClub": "FC Domicile",
                    "kickoff": "2025-11-08T15:00:00Z", "status": "Finished", "homeScore": 0, "awayScore": 0,
                    "performances": [ { "player": "Joueur Fantôme", "side": "Home", "minutes": 200 } ] } ]
                """;
            var report = service.Import(json, MatchImportFormat.Json);
            True(!report.IsValid && !report.Imported && MatchCount() == before, "Des données ont été écrites malgré les erreurs.");
            True(report.Errors.Any(e => e.Location == "Match 2" && e.Message.Contains("Compétition introuvable")), "Compétition inconnue non signalée.");
            True(report.Errors.All(e => e.Location.StartsWith("Match 2")), "Erreur attribuée au mauvais match : " + string.Join(" | ", report.Errors));
        });

        check("[Import] Écriture atomique : échec SQLite = annulation complète", () =>
        {
            int before = MatchCount();
            var a = fx.NewMatch(kickoff: new DateTimeOffset(2026, 1, 1, 15, 0, 0, TimeSpan.Zero));
            var b = fx.NewMatch(kickoff: new DateTimeOffset(2026, 1, 8, 15, 0, 0, TimeSpan.Zero));
            b.Id = a.Id; // conflit de clé primaire sur le second match
            Throws<SqliteException>(() => writer.Write(new[]
            {
                new MatchImportBatch { MatchId = a.Id, NewMatch = a },
                new MatchImportBatch { MatchId = b.Id, NewMatch = b }
            }), "Conflit non détecté.");
            True(MatchCount() == before, "Le premier match a été conservé malgré l'échec.");
        });

        var existing = matchService.Create(fx.NewMatch(MatchStatus.Finished, 2, 1, kickoff: new DateTimeOffset(2025, 12, 6, 15, 0, 0, TimeSpan.Zero)));

        check("[Import] CSV de performances : séparateur, décimales françaises, guillemets, doublons", () =>
        {
            string csv =
                "matchId;player;side;starter;position;minutes;goals;passesCompleted;passesAttempted;expectedGoals;distanceKm\r\n" +
                $"{existing.Id};\"Joueur Domicile\";Domicile;oui;ST;90;2;20;25;1,25;10,5\r\n" +
                $"{existing.Id};{fx.HomePlayer2.Id};Home;non;CM;30;0;10;12;;\r\n";
            var report = service.Import(csv, MatchImportFormat.Csv);
            True(report.Imported && report.UpdatedMatches == 1 && report.Performances == 2, "Import CSV refusé : " + string.Join(" | ", report.Errors));
            var perf = fx.Performances.GetByMatchAndPlayer(existing.Id, fx.HomePlayer.Id)!;
            True(perf.ExpectedGoals == 1.25 && perf.DistanceKm == 10.5 && perf.IsStarter, "Valeurs CSV mal lues.");
            True(fx.Performances.GetByMatchAndPlayer(existing.Id, fx.HomePlayer2.Id)!.ExpectedGoals is null, "xG vide lu comme 0.");

            var again = service.Validate(csv, MatchImportFormat.Csv);
            True(!again.IsValid && again.Errors.Any(e => e.Location == "Ligne 2" && e.Message.Contains("existe déjà")), "Doublon de performance accepté.");
            var bad = service.Validate($"matchId,player,side,minutes\n{existing.Id},Joueur Domicile,Home,abc\n", MatchImportFormat.Csv);
            True(bad.Errors.Any(e => e.Location == "Ligne 2" && e.Message.Contains("minutes")), "Valeur non numérique acceptée.");
        });

        check("[Import] CSV d'événements : chronologie contrôlée avec l'existant", () =>
        {
            string csv =
                "matchId;minute;addedTime;type;side;player;relatedPlayer;pitchX;pitchY;description\n" +
                $"{existing.Id};70;0;SecondYellowCard;Home;Joueur Domicile;;;;\n" +
                $"{existing.Id};10;0;YellowCard;Home;Joueur Domicile;;;;\n" +
                $"{existing.Id};50;0;Goal;Away;Joueur Domicile;;;;\n";
            var report = service.Validate(csv, MatchImportFormat.Csv);
            True(!report.IsValid && report.Errors.Count == 1 && report.Errors[0].Location == "Ligne 4"
                 && report.Errors[0].Message.Contains("autre équipe"), "Contrôles incorrects : " + string.Join(" | ", report.Errors));

            var ok = service.Import(csv.Replace(";50;0;Goal;Away;Joueur Domicile", ";50;0;Goal;Home;Joueur Domicile"), MatchImportFormat.Csv);
            True(ok.Imported && ok.Events == 3, "Import d'événements refusé : " + string.Join(" | ", ok.Errors));
            True(ok.Warnings.Any(w => w.Message.Contains("ne correspondent pas au score")), "Incohérence de score non signalée.");

            var red = service.Validate($"matchId;minute;type;side;player\n{existing.Id};80;YellowCard;Home;Joueur Domicile\n", MatchImportFormat.Csv);
            True(red.Errors.Any(e => e.Message.Contains("expulsé")), "Carton après expulsion accepté (contrôle avec l'existant).");
        });

        check("[Import] CSV de matchs, doublons et formats refusés", () =>
        {
            string csv =
                "competition;season;round;homeClub;awayClub;kickoff;status\n" +
                "Ligue Test;2026/2027;J1;FC Domicile;AS Extérieur;09/08/2026 18:00;Scheduled\n" +
                "Ligue Test;2026/2027;J1;FC Domicile;AS Extérieur;09/08/2026 18:00;Scheduled\n";
            var report = service.Validate(csv, MatchImportFormat.Csv);
            True(!report.IsValid && report.Errors.Single().Location == "Ligne 3", "Doublon dans le fichier non détecté.");

            var once = service.Import(string.Join("\n", csv.Split('\n').Take(2)), MatchImportFormat.Csv);
            True(once.Imported && once.NewMatches == 1, "Import CSV de match refusé : " + string.Join(" | ", once.Errors));
            var match = fx.Matches.Search(new MatchSearchCriteria { Season = "2026/2027" }).Single();
            True(match.KickoffAt.LocalDateTime.Month == 8 && match.KickoffAt.LocalDateTime.Day == 9, "Date lue au format mois/jour.");
            True(!service.Validate(string.Join("\n", csv.Split('\n').Take(2)), MatchImportFormat.Csv).IsValid, "Match déjà en base accepté.");

            True(!service.Validate("colonne;inconnue\n1;2\n", MatchImportFormat.Csv).IsValid, "En-tête inconnu accepté.");
            True(service.Validate("{ \"matches\": [ { \"homeScore\": \"deux\" } ] }", MatchImportFormat.Json).Errors.Single().Message.StartsWith("JSON invalide"), "JSON invalide accepté.");
            True(!service.Validate("   ", MatchImportFormat.Json).IsValid, "Fichier vide accepté.");
        });
    }
}
