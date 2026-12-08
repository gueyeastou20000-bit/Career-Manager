using Carreer_manager.Data;
using Carreer_manager.Data.Migrations;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// F1 — Persistance du module Match &amp; Performance (migration 2 et repositories).
/// </summary>
internal static class MatchPersistenceTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        check("[Matchs] Migration 1 -> 2 conserve les performances historiques", MigrationKeepsLegacyRows);

        using var fx = new MatchTestFixture();

        check("[Matchs] Schéma en version 9 (Settings + M4 + Auth/Session + PlayerMedia + Scouting + Intégrité + Index)", () =>
        {
            True(Convert.ToInt32(fx.Scalar("PRAGMA user_version;")) == 9,
                "L'initialiseur courant n'a pas appliqué la version 9.");
            foreach (string table in new[] { "Matches", "UserSessions", "UserClubs", "PlayerMedia", "UserSettings" })
            {
                long count = Convert.ToInt64(fx.Scalar(
                    "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$name;",
                    ("$name", table)));
                True(count == 1, $"Table attendue absente après migration v4 : {table}.");
            }
        });

        check("[Matchs] Ajout, lecture et mise à jour d'un match", () =>
        {
            var match = fx.NewMatch(MatchStatus.Scheduled, null, null);
            fx.Matches.Add(match);
            var saved = fx.Matches.GetById(match.Id) ?? throw new Exception("Match introuvable.");
            True(saved.HomeClubId == fx.HomeClubId && saved.Season == "2025/2026"
                 && saved.HomeScore is null && saved.KickoffAt == match.KickoffAt, "Données du match incorrectes.");

            saved.Status = MatchStatus.Finished;
            saved.HomeScore = 3;
            saved.AwayScore = 0;
            fx.Matches.Update(saved);
            var updated = fx.Matches.GetById(match.Id)!;
            True(updated.Status == MatchStatus.Finished && updated.HomeScore == 3, "Mise à jour non persistée.");
        });

        check("[Matchs] Recherche combinée par compétition, saison, club, équipe, date et statut", () =>
        {
            var older = fx.NewMatch(season: "2024/2025", kickoff: new DateTimeOffset(2024, 10, 1, 18, 0, 0, TimeSpan.Zero));
            older.AwayTeamName = "U19";
            fx.Matches.Add(older);

            True(fx.Matches.Search(new MatchSearchCriteria { Season = "2024/2025" }).Single().Id == older.Id, "Filtre saison.");
            True(fx.Matches.Search(new MatchSearchCriteria { TeamName = "u19" }).Single().Id == older.Id, "Filtre équipe.");
            True(fx.Matches.Search(new MatchSearchCriteria { ClubId = fx.AwayClubId }).Any(m => m.Id == older.Id), "Filtre club (extérieur).");
            True(fx.Matches.Search(new MatchSearchCriteria
            {
                CompetitionId = fx.CompetitionFor("2024/2025"),
                From = new DateTimeOffset(2024, 9, 1, 0, 0, 0, TimeSpan.Zero),
                To = new DateTimeOffset(2024, 12, 1, 0, 0, 0, TimeSpan.Zero),
                Status = MatchStatus.Finished
            }).Single().Id == older.Id, "Filtres compétition + période + statut.");

            var all = fx.Matches.Search(new MatchSearchCriteria());
            True(all.Count >= 2 && all[0].KickoffAt >= all[^1].KickoffAt, "Tri par date décroissante.");
            True(fx.Matches.GetSeasons().SequenceEqual(new[] { "2025/2026", "2024/2025" }), "Liste des saisons.");
        });

        check("[Matchs] SQLite refuse un match opposant un club à lui-même", () =>
        {
            var invalid = fx.NewMatch();
            invalid.AwayClubId = invalid.HomeClubId;
            Throws<SqliteException>(() => fx.Matches.Add(invalid), "Contrainte CHECK non appliquée.");
        });

        check("[Matchs] Événements : séquence automatique et ordre chronologique", () =>
        {
            var match = fx.NewMatch();
            fx.Matches.Add(match);
            var late = new MatchEvent { MatchId = match.Id, Type = MatchEventType.Goal, Side = TeamSide.Home, PlayerId = fx.HomePlayer.Id, RelatedPlayerId = fx.HomePlayer2.Id, Minute = 90, AddedTime = 2 };
            var kickOff = new MatchEvent { MatchId = match.Id, Type = MatchEventType.KickOff, Minute = 0 };
            var card = new MatchEvent { MatchId = match.Id, Type = MatchEventType.YellowCard, Side = TeamSide.Away, PlayerId = fx.AwayPlayer.Id, Minute = 34 };
            fx.Events.Add(late);
            fx.Events.Add(kickOff);
            fx.Events.Add(card);

            True(late.Sequence == 1 && kickOff.Sequence == 2 && card.Sequence == 3, "Séquences attribuées incorrectes.");
            var timeline = fx.Events.GetByMatchId(match.Id);
            True(timeline.Select(e => e.Id).SequenceEqual(new[] { kickOff.Id, card.Id, late.Id }), "Ordre chronologique incorrect.");
            True(timeline[2].DisplayMinute == "90+2'", "Affichage du temps additionnel.");
            True(fx.Events.GetByPlayerId(fx.HomePlayer2.Id).Single().Id == late.Id, "Recherche par joueur associé.");
        });

        check("[Matchs] Performance : statistiques, xG indisponible et unicité joueur/match", () =>
        {
            var match = fx.NewMatch();
            fx.Matches.Add(match);
            var perf = new MatchPerformance
            {
                MatchId = match.Id, PlayerId = fx.HomePlayer.Id, MatchDate = new DateOnly(2025, 9, 14),
                Opponent = "AS Extérieur", TeamSide = TeamSide.Home, IsStarter = true, Position = "ST",
                ShirtNumber = 9, MinutesPlayed = 90, Goals = 1, Shots = 4, ShotsOnTarget = 2,
                PassesCompleted = 20, PassesAttempted = 25, DistanceKm = 10.4, ExpectedGoals = null
            };
            fx.Performances.Add(perf);

            var saved = fx.Performances.GetByMatchAndPlayer(match.Id, fx.HomePlayer.Id) ?? throw new Exception("Performance introuvable.");
            True(saved.ExpectedGoals is null && saved.DistanceKm == 10.4 && saved.PassAccuracyPct == 80.0
                 && saved.TeamSide == TeamSide.Home && saved.IsStarter, "Lecture de la performance incorrecte.");

            var duplicate = new MatchPerformance { MatchId = match.Id, PlayerId = fx.HomePlayer.Id, MatchDate = perf.MatchDate };
            Throws<SqliteException>(() => fx.Performances.Add(duplicate), "Doublon joueur/match accepté.");

            fx.PitchEvents.Add(new PitchEvent { MatchPerformanceId = perf.Id, Type = EventType.Shot, StartX = 88, StartY = 45, EndX = 100, EndY = 50, Minute = 12, IsSuccessful = true, ExpectedGoals = 0.31 });
            var actions = fx.PitchEvents.GetByMatchId(match.Id);
            True(actions.Count == 1 && actions[0].ExpectedGoals == 0.31 && actions[0].IsSuccessful == true, "Action terrain incorrecte.");
        });

        check("[Matchs] Statistiques collectives : création puis remplacement", () =>
        {
            var match = fx.NewMatch();
            fx.Matches.Add(match);
            fx.Matches.UpsertTeamStats(new MatchTeamStats { MatchId = match.Id, Side = TeamSide.Home, PossessionPct = 55, PassesCompleted = 400, PassesAttempted = 480 });
            fx.Matches.UpsertTeamStats(new MatchTeamStats { MatchId = match.Id, Side = TeamSide.Home, PossessionPct = 58, Corners = 6 });
            var stats = fx.Matches.GetTeamStats(match.Id);
            True(stats.Count == 1 && stats[0].PossessionPct == 58 && stats[0].Corners == 6 && stats[0].PassesCompleted is null,
                "Le remplacement des statistiques collectives est incorrect.");
        });

        check("[Matchs] Évaluations : auteur, date conservés et suppression du match refusée", () =>
        {
            var match = fx.NewMatch();
            fx.Matches.Add(match);
            var rating = new PlayerMatchRating
            {
                MatchId = match.Id, PlayerId = fx.HomePlayer.Id, AuthorId = fx.AnalystId,
                AuthorRole = UserRole.VideoAnalyst, Technical = 7.5, Tactical = 7, Physical = 6.5,
                Mental = 8, Collective = 7, Overall = 7.2, Comment = "Bon match"
            };
            fx.Ratings.Add(rating);
            var saved = fx.Ratings.GetByMatchId(match.Id).Single();
            True(saved.AuthorId == fx.AnalystId && saved.AuthorRole == UserRole.VideoAnalyst
                 && saved.EvaluatedAt == rating.EvaluatedAt && saved.Overall == 7.2, "Évaluation incorrecte.");

            Throws<SqliteException>(() => fx.Matches.Delete(match.Id), "Un match évalué a pu être supprimé.");

            var outOfRange = new PlayerMatchRating { MatchId = match.Id, PlayerId = fx.HomePlayer.Id, AuthorId = fx.AnalystId, Technical = 11 };
            Throws<SqliteException>(() => fx.Ratings.Add(outOfRange), "Note hors bornes acceptée.");
        });

        check("[Matchs] Suppression d'un match non évalué : cascade sur événements et performances", () =>
        {
            var match = fx.NewMatch();
            fx.Matches.Add(match);
            fx.Events.Add(new MatchEvent { MatchId = match.Id, Type = MatchEventType.KickOff });
            fx.Performances.Add(new MatchPerformance { MatchId = match.Id, PlayerId = fx.AwayPlayer.Id, MatchDate = new DateOnly(2025, 9, 14) });
            True(fx.Matches.Delete(match.Id), "Suppression non effectuée.");
            True(fx.Events.GetByMatchId(match.Id).Count == 0 && fx.Performances.GetByMatchId(match.Id).Count == 0, "Cascade non appliquée.");
        });

        check("[Matchs] Statistiques de saison : upsert sur joueur + saison + compétition", () =>
        {
            fx.SeasonStats.Upsert(new PlayerSeasonStat { PlayerId = fx.AwayPlayer.Id, Season = "2025/2026", Competition = "Ligue Test", Goals = 1 });
            fx.SeasonStats.Upsert(new PlayerSeasonStat { PlayerId = fx.AwayPlayer.Id, Season = "2025/2026", Competition = "Ligue Test", Goals = 4 });
            var stats = fx.SeasonStats.GetByPlayerId(fx.AwayPlayer.Id);
            True(stats.Count == 1 && stats[0].Goals == 4, "Upsert des statistiques de saison incorrect.");
        });

        check("[Matchs] Lecture seule des compétitions et clubs", () =>
        {
            True(fx.References.GetCompetition(fx.CompetitionId)?.Name == "Ligue Test", "Compétition introuvable.");
            True(fx.References.GetClubs().Count == 2 && fx.References.GetClub(fx.AwayClubId)?.Name == "AS Extérieur", "Clubs incorrects.");
        });
    }

    private static void MigrationKeepsLegacyRows()
    {
        string path = Path.Combine(Path.GetTempPath(), $"cm_migration_{Guid.NewGuid():N}.db");
        try
        {
            var connectionString = new SqliteConnectionStringBuilder { DataSource = path }.ToString();
            var factory = new DatabaseConnectionFactory(connectionString);
            Guid playerId = Guid.NewGuid();
            Guid perfId = Guid.NewGuid();

            using (var connection = factory.CreateOpenConnection())
            {
                new DatabaseMigrator(new IDatabaseMigration[] { new InitialSchemaMigration() })
                    .ApplyPendingMigrations(connection);

                using var command = connection.CreateCommand();
                command.CommandText = """
                    INSERT INTO Players (Id, FullName, BirthDate, PrimaryPosition)
                    VALUES ($p, 'Ancien Joueur', '1999-01-01', 'Forward');
                    INSERT INTO MatchPerformances (Id, PlayerId, MatchDate, Opponent, MinutesPlayed, ExpectedGoals)
                    VALUES ($m, $p, '2024-03-01', 'Adversaire historique', 75, 0.4);
                    """;
                command.Parameters.AddWithValue("$p", playerId.ToString("D"));
                command.Parameters.AddWithValue("$m", perfId.ToString("D"));
                command.ExecuteNonQuery();
            }

            new DatabaseInitializer(path).Initialize();

            var legacy = new Data.Repositories.SQLite.SqliteMatchPerformanceRepository(factory).GetById(perfId)
                ?? throw new Exception("La performance historique a disparu.");
            True(legacy.MatchId is null && legacy.ExpectedGoals == 0.4 && legacy.DistanceKm is null
                 && legacy.Opponent == "Adversaire historique", "Données historiques altérées par la migration.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (string file in new[] { path, path + "-shm", path + "-wal" })
            {
                try { if (File.Exists(file)) File.Delete(file); } catch (IOException) { }
            }
        }
    }
}
