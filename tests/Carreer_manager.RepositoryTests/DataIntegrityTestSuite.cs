using Carreer_manager.Data;
using Carreer_manager.Data.Migrations;
using Microsoft.Data.Sqlite;
using static Carreer_manager.RepositoryTests.TestAssert;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// Migration 8 — corrections d'intégrité : matchs rattachés aux compétitions,
/// liens contrôlés, e-mails uniques sans casse, jetons hachés, notes révisées.
/// Chaque test part d'une base en version 7 contenant des données « à l'ancienne ».
/// </summary>
internal static class DataIntegrityTestSuite
{
    private static readonly string League = Guid.NewGuid().ToString("D");
    private static readonly string Home = Guid.NewGuid().ToString("D");
    private static readonly string Away = Guid.NewGuid().ToString("D");
    private static readonly string Match = Guid.NewGuid().ToString("D");
    private static readonly string Player = Guid.NewGuid().ToString("D");
    private static readonly string Author = Guid.NewGuid().ToString("D");
    private static readonly string Rating1 = Guid.NewGuid().ToString("D");
    private static readonly string Rating2 = Guid.NewGuid().ToString("D");

    public static void Run(Action<string, Action> check)
    {
        check("[Intégrité] v7 → v8 : les matchs pointent vers une compétition (ligue + saison)", () => WithUpgradedDatabase(db =>
        {
            string competition = db.Text("SELECT CompetitionId FROM Matches WHERE Id=$id;", ("$id", Match));
            True(db.Long("SELECT COUNT(*) FROM Competitions WHERE Id=$c AND LeagueId=$l AND Season='2025/2026';", ("$c", competition), ("$l", League)) == 1,
                "Le match n'est pas rattaché à la compétition Ligue + saison.");
            True(db.Long("SELECT COUNT(*) FROM CompetitionClubs WHERE CompetitionId=$c;", ("$c", competition)) == 2,
                "Les clubs du match ne participent pas à la compétition.");
            True(db.Long("SELECT COUNT(*) FROM MatchPerformances WHERE MatchId=$id;", ("$id", Match)) == 1,
                "La performance liée au match a été perdue pendant la reconstruction.");
            True(db.Long("SELECT COUNT(*) FROM pragma_foreign_key_check;") == 0, "Clés étrangères invalides après migration.");
            Throws<SqliteException>(() => db.Exec("DELETE FROM Competitions WHERE Id=$c;", ("$c", competition)),
                "Une compétition utilisée par un match a pu être supprimée.");
        }));

        check("[Intégrité] la saison d'un match doit être celle de sa compétition", () => WithUpgradedDatabase(db =>
        {
            Throws<SqliteException>(() => db.Exec("UPDATE Matches SET Season='2030/2031' WHERE Id=$id;", ("$id", Match)),
                "Une saison incohérente avec la compétition a été acceptée.");
        }));

        check("[Intégrité] liens sans clé étrangère contrôlés et remis à NULL à la suppression", () => WithUpgradedDatabase(db =>
        {
            Throws<SqliteException>(() => db.Exec("UPDATE Players SET SubmittedByUserId=$u WHERE Id=$p;", ("$u", Guid.NewGuid().ToString("D")), ("$p", Player)),
                "Un auteur inexistant a été accepté.");
            Throws<SqliteException>(() => db.Exec("UPDATE Users SET LinkedPlayerId=$p WHERE Id=$u;", ("$p", Guid.NewGuid().ToString("D")), ("$u", Author)),
                "Un joueur lié inexistant a été accepté.");
            True(db.Long("SELECT COUNT(*) FROM Users WHERE LinkedPlayerId IS NOT NULL;") == 0,
                "La référence orpheline existante n'a pas été nettoyée.");

            string scout = Guid.NewGuid().ToString("D");
            db.Exec("INSERT INTO Users (Id, FullName, Email, Role) VALUES ($id, 'Scout', 'scout.integrite@test.local', 0);", ("$id", scout));
            db.Exec("UPDATE Players SET SubmittedByUserId=$u WHERE Id=$p;", ("$u", scout), ("$p", Player));
            db.Exec("DELETE FROM Users WHERE Id=$u;", ("$u", scout));
            True(db.Long("SELECT COUNT(*) FROM Players WHERE Id=$p AND SubmittedByUserId IS NULL;", ("$p", Player)) == 1,
                "La suppression de l'utilisateur n'a pas remis le lien à NULL.");
        }));

        check("[Intégrité] e-mails uniques sans tenir compte de la casse", () => WithUpgradedDatabase(db =>
        {
            True(db.Text("SELECT Email FROM Users WHERE Id=$id;", ("$id", Author)) == "auteur@test.local",
                "L'e-mail existant n'a pas été normalisé en minuscules.");
            Throws<SqliteException>(() => db.Exec("INSERT INTO Users (Id, FullName, Email, Role) VALUES ($id, 'Doublon', 'AUTEUR@Test.Local', 1);",
                ("$id", Guid.NewGuid().ToString("D"))), "Un doublon d'e-mail avec une autre casse a été accepté.");
        }));

        check("[Intégrité] jetons de session hachés et sessions expirées purgées", () => WithUpgradedDatabase(db =>
        {
            string token = db.Text("SELECT SessionToken FROM UserSessions WHERE Id='active-session';");
            True(token == DataIntegrityMigration.HashSessionToken("jeton-en-clair") && token.StartsWith("sha256:", StringComparison.Ordinal),
                "Le jeton de session est resté en clair.");
            True(db.Long("SELECT COUNT(*) FROM UserSessions WHERE Id='old-session';") == 0, "Une session expirée depuis longtemps n'a pas été purgée.");
            True(db.Long("SELECT COUNT(*) FROM UserSessions WHERE Id='expired-session' AND RevokedAt IS NOT NULL;") == 1,
                "Une session expirée n'a pas été révoquée.");
        }));

        check("[Intégrité] un joueur dont une note a été révisée peut être supprimé", () => WithUpgradedDatabase(db =>
        {
            db.Exec("DELETE FROM Players WHERE Id=$p;", ("$p", Player));
            True(db.Long("SELECT COUNT(*) FROM PlayerMatchRatings;") == 0, "Les notes du joueur n'ont pas été supprimées en cascade.");
        }));
    }

    private static void WithUpgradedDatabase(Action<TestDb> test)
    {
        string path = Path.Combine(Path.GetTempPath(), $"cm_integrity_{Guid.NewGuid():N}.db");
        try
        {
            var db = new TestDb(new DatabaseConnectionFactory(new SqliteConnectionStringBuilder { DataSource = path }.ToString()));
            using (var connection = db.Factory.CreateOpenConnection())
            {
                new DatabaseMigrator(new IDatabaseMigration[]
                {
                    new InitialSchemaMigration(), new AddUserSettingsMigration(), new MatchPerformanceSchemaMigration(),
                    new AuthSessionSchemaMigration(), new PlayerMediaSchemaMigration(), new EnsureUserSettingsMigration(),
                    new ScoutingWorkflowMigration()
                }).ApplyPendingMigrations(connection);
            }

            string now = DateTimeOffset.UtcNow.ToString("O");
            db.Exec("""
                INSERT INTO Leagues (Id, Name, Country) VALUES ($l, 'Ligue Intégrité', 'FR');
                INSERT INTO Clubs (Id, LeagueId, Name) VALUES ($h, $l, 'Club A'), ($a, $l, 'Club B');
                INSERT INTO Users (Id, FullName, Email, Role, LinkedPlayerId) VALUES ($u, 'Auteur', ' Auteur@Test.Local ', 1, 'joueur-inexistant');
                INSERT INTO Players (Id, ClubId, FullName, BirthDate, PrimaryPosition) VALUES ($p, $h, 'Joueur', '2000-01-01', 'Forward');
                INSERT INTO Matches (Id, CompetitionId, Season, HomeClubId, AwayClubId, KickoffAt, Status, HomeScore, AwayScore, CreatedAt, UpdatedAt)
                VALUES ($m, $l, '2025/2026', $h, $a, '2025-09-14T15:00:00.0000000+00:00', 2, 1, 0, $now, $now);
                INSERT INTO MatchPerformances (Id, PlayerId, MatchDate, MatchId) VALUES ($perf, $p, '2025-09-14', $m);
                INSERT INTO PlayerMatchRatings (Id, MatchId, PlayerId, AuthorId, AuthorRole, EvaluatedAt, Technical, Tactical, Physical, Mental, Collective, Overall)
                VALUES ($r1, $m, $p, $u, 1, $now, 6, 6, 6, 6, 6, 6);
                INSERT INTO PlayerMatchRatings (Id, MatchId, PlayerId, AuthorId, AuthorRole, EvaluatedAt, Technical, Tactical, Physical, Mental, Collective, Overall, SupersedesRatingId)
                VALUES ($r2, $m, $p, $u, 1, $now, 7, 7, 7, 7, 7, 7, $r1);
                INSERT INTO UserSessions (Id, UserId, SessionToken, CreatedAt, ExpiresAt, LastActivityAt)
                VALUES ('active-session', $u, 'jeton-en-clair', $now, $future, $now),
                       ('expired-session', $u, 'jeton-expire', $now, $past, $now),
                       ('old-session', $u, 'jeton-ancien', $now, $longAgo, $now);
                """,
                ("$l", League), ("$h", Home), ("$a", Away), ("$u", Author), ("$p", Player), ("$m", Match),
                ("$perf", Guid.NewGuid().ToString("D")), ("$r1", Rating1), ("$r2", Rating2), ("$now", now),
                ("$future", DateTimeOffset.UtcNow.AddHours(4).ToString("O")),
                ("$past", DateTimeOffset.UtcNow.AddHours(-1).ToString("O")),
                ("$longAgo", DateTimeOffset.UtcNow.AddDays(-60).ToString("O")));

            new DatabaseInitializer(path).Initialize();
            True(db.Long("PRAGMA user_version;") == 9, "Les migrations 8 et 9 n'ont pas été appliquées.");
            True(db.Long("SELECT COUNT(*) FROM sqlite_master WHERE name = 'IX_PlayerMatchRatings_SupersedesRatingId';") == 1, "Index de performance absent.");
            test(db);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
            if (File.Exists(path + ".avant-v9.bak")) File.Delete(path + ".avant-v9.bak");
        }
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new Exception(message);
    }

    private sealed class TestDb(DatabaseConnectionFactory factory)
    {
        public DatabaseConnectionFactory Factory { get; } = factory;

        public void Exec(string sql, params (string Name, object Value)[] parameters)
        {
            using var connection = Factory.CreateOpenConnection();
            using var command = Prepare(connection, sql, parameters);
            command.ExecuteNonQuery();
        }

        public long Long(string sql, params (string Name, object Value)[] parameters)
        {
            using var connection = Factory.CreateOpenConnection();
            using var command = Prepare(connection, sql, parameters);
            return Convert.ToInt64(command.ExecuteScalar());
        }

        public string Text(string sql, params (string Name, object Value)[] parameters)
        {
            using var connection = Factory.CreateOpenConnection();
            using var command = Prepare(connection, sql, parameters);
            return Convert.ToString(command.ExecuteScalar()) ?? string.Empty;
        }

        private static SqliteCommand Prepare(SqliteConnection connection, string sql, (string Name, object Value)[] parameters)
        {
            var command = connection.CreateCommand();
            command.CommandText = sql;
            foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
            return command;
        }
    }
}
