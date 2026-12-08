using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>
/// Migration 8 : corrections d'intégrité relevées par l'analyse de la base.
/// <list type="bullet">
/// <item>Les matchs sont rattachés à une vraie compétition (table Competitions,
/// une ligne par ligue et par saison) au lieu de la table Leagues.</item>
/// <item>Les liens qui n'avaient pas de clé étrangère sont contrôlés par des
/// déclencheurs (refus d'une référence inexistante, mise à NULL à la suppression).</item>
/// <item>Supprimer un joueur dont une note a été révisée ne bloque plus.</item>
/// <item>E-mails uniques sans tenir compte de la casse.</item>
/// <item>Jetons de session hachés (SHA-256), sessions expirées révoquées puis purgées.</item>
/// <item>Chemins médias absolus situés dans le dossier média convertis en chemins relatifs.</item>
/// </list>
/// Aucune donnée métier n'est supprimée, à l'exception des sessions expirées
/// depuis plus de <see cref="ExpiredSessionRetentionDays"/> jours.
/// </summary>
public sealed class DataIntegrityMigration : IDatabaseMigration
{
    public const int ExpiredSessionRetentionDays = 30;
    public const string SessionTokenHashPrefix = "sha256:";

    public int Version => 8;

    public string Description => "Intégrité : matchs → compétitions, liens contrôlés, sessions hachées, médias relatifs";

    // La table Matches est reconstruite : les clés étrangères doivent être désactivées.
    public bool RequiresForeignKeysOff => true;

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        RebuildMatchesOnCompetitions(connection, transaction);
        AddReferenceTriggers(connection, transaction);
        AddRatingRevisionCleanup(connection, transaction);
        EnforceCaseInsensitiveEmail(connection, transaction);
        HashAndPurgeSessions(connection, transaction);
        MakeMediaPathsRelative(connection, transaction);

        Execute(connection, transaction, """
            CREATE INDEX IF NOT EXISTS IX_UserClubs_ClubId ON UserClubs (ClubId);
            """);
    }

    /// <summary>Calcule la valeur stockée d'un jeton de session (idempotent).</summary>
    public static string HashSessionToken(string token)
    {
        ArgumentNullException.ThrowIfNull(token);
        if (token.StartsWith(SessionTokenHashPrefix, StringComparison.Ordinal))
            return token;
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return SessionTokenHashPrefix + Convert.ToHexString(hash).ToLowerInvariant();
    }

    // ------------------------------------------------------------------ Matches

    private static void RebuildMatchesOnCompetitions(SqliteConnection connection, SqliteTransaction transaction)
    {
        // 1. Une compétition par couple (ligue, saison) encore référencé par un match.
        Execute(connection, transaction, """
            INSERT INTO Competitions (Id, LeagueId, Name, Season, Type, Country, StartDate, EndDate, IsActive)
            SELECT lower(hex(randomblob(4)) || '-' || hex(randomblob(2)) || '-4' || substr(hex(randomblob(2)), 2) || '-' ||
                         substr('89ab', 1 + (abs(random()) % 4), 1) || substr(hex(randomblob(2)), 2) || '-' || hex(randomblob(6))),
                   l.Id, l.Name, x.Season, 0, l.Country, NULL, NULL, 0
            FROM (SELECT DISTINCT m.CompetitionId AS LeagueId, m.Season
                  FROM Matches m
                  WHERE NOT EXISTS (SELECT 1 FROM Competitions c WHERE c.Id = m.CompetitionId)) x
            JOIN Leagues l ON l.Id = x.LeagueId
            WHERE NOT EXISTS (SELECT 1 FROM Competitions c WHERE c.LeagueId = x.LeagueId AND c.Season = x.Season);
            """);

        long unresolved = Scalar(connection, transaction, """
            SELECT COUNT(*) FROM Matches m
            WHERE NOT EXISTS (SELECT 1 FROM Competitions c WHERE c.Id = m.CompetitionId)
              AND NOT EXISTS (SELECT 1 FROM Competitions c WHERE c.LeagueId = m.CompetitionId AND c.Season = m.Season);
            """);
        if (unresolved > 0)
            throw new InvalidOperationException(
                $"{unresolved} match(s) ne peuvent être rattachés à aucune compétition : migration 8 annulée.");

        // 2. Procédure SQLite de reconstruction : nouvelle table, copie, suppression, renommage.
        Execute(connection, transaction, """
            DROP TABLE IF EXISTS Matches_v8;
            CREATE TABLE Matches_v8 (
                Id TEXT PRIMARY KEY,
                CompetitionId TEXT NOT NULL,
                Season TEXT NOT NULL,
                Round TEXT NOT NULL DEFAULT '',
                HomeClubId TEXT NOT NULL,
                AwayClubId TEXT NOT NULL,
                HomeTeamName TEXT NOT NULL DEFAULT '',
                AwayTeamName TEXT NOT NULL DEFAULT '',
                KickoffAt TEXT NOT NULL,
                Stadium TEXT NOT NULL DEFAULT '',
                Status INTEGER NOT NULL DEFAULT 0,
                HomeScore INTEGER NULL,
                AwayScore INTEGER NULL,
                HomeFormation TEXT NOT NULL DEFAULT '',
                AwayFormation TEXT NOT NULL DEFAULT '',
                Notes TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL,
                UpdatedAt TEXT NOT NULL,
                CONSTRAINT FK_Matches_Competitions FOREIGN KEY (CompetitionId)
                    REFERENCES Competitions (Id) ON DELETE RESTRICT,
                CONSTRAINT FK_Matches_HomeClub FOREIGN KEY (HomeClubId)
                    REFERENCES Clubs (Id) ON DELETE RESTRICT,
                CONSTRAINT FK_Matches_AwayClub FOREIGN KEY (AwayClubId)
                    REFERENCES Clubs (Id) ON DELETE RESTRICT,
                CONSTRAINT CK_Matches_DistinctClubs CHECK (HomeClubId <> AwayClubId),
                CONSTRAINT CK_Matches_Status CHECK (Status BETWEEN 0 AND 4),
                CONSTRAINT CK_Matches_Scores CHECK (
                    (HomeScore IS NULL OR HomeScore >= 0) AND
                    (AwayScore IS NULL OR AwayScore >= 0))
            );

            INSERT INTO Matches_v8 (Id, CompetitionId, Season, Round, HomeClubId, AwayClubId, HomeTeamName,
                AwayTeamName, KickoffAt, Stadium, Status, HomeScore, AwayScore, HomeFormation, AwayFormation,
                Notes, CreatedAt, UpdatedAt)
            SELECT m.Id,
                   COALESCE(
                       (SELECT c.Id FROM Competitions c WHERE c.Id = m.CompetitionId),
                       (SELECT MIN(c.Id) FROM Competitions c WHERE c.LeagueId = m.CompetitionId AND c.Season = m.Season)),
                   m.Season, m.Round, m.HomeClubId, m.AwayClubId, m.HomeTeamName, m.AwayTeamName, m.KickoffAt,
                   m.Stadium, m.Status, m.HomeScore, m.AwayScore, m.HomeFormation, m.AwayFormation, m.Notes,
                   m.CreatedAt, m.UpdatedAt
            FROM Matches m;

            DROP TABLE Matches;
            ALTER TABLE Matches_v8 RENAME TO Matches;

            CREATE INDEX IF NOT EXISTS IX_Matches_Competition_Season ON Matches (CompetitionId, Season);
            CREATE INDEX IF NOT EXISTS IX_Matches_HomeClubId ON Matches (HomeClubId);
            CREATE INDEX IF NOT EXISTS IX_Matches_AwayClubId ON Matches (AwayClubId);
            CREATE INDEX IF NOT EXISTS IX_Matches_KickoffAt ON Matches (KickoffAt);

            -- Les clubs d'un match participent à sa compétition.
            INSERT OR IGNORE INTO CompetitionClubs (CompetitionId, ClubId)
            SELECT CompetitionId, HomeClubId FROM Matches
            UNION
            SELECT CompetitionId, AwayClubId FROM Matches;

            -- La saison d'un match est celle de sa compétition (quand elle est renseignée).
            CREATE TRIGGER IF NOT EXISTS TR_Matches_Season_Insert
            BEFORE INSERT ON Matches
            WHEN EXISTS (SELECT 1 FROM Competitions c
                         WHERE c.Id = NEW.CompetitionId AND c.Season <> '' AND c.Season <> NEW.Season)
            BEGIN
                SELECT RAISE(ABORT, 'La saison du match ne correspond pas à celle de sa compétition.');
            END;

            CREATE TRIGGER IF NOT EXISTS TR_Matches_Season_Update
            BEFORE UPDATE OF CompetitionId, Season ON Matches
            WHEN EXISTS (SELECT 1 FROM Competitions c
                         WHERE c.Id = NEW.CompetitionId AND c.Season <> '' AND c.Season <> NEW.Season)
            BEGIN
                SELECT RAISE(ABORT, 'La saison du match ne correspond pas à celle de sa compétition.');
            END;
            """);
    }

    // ------------------------------------------------------- Liens sans clé étrangère

    private sealed record Link(string Table, string Column, string ParentTable, string Label);

    private static readonly Link[] Links =
    {
        new("ScoutingReports", "EngagementId", "ScoutEngagements", "accord de scouting"),
        new("ScoutingReports", "ManagerId", "Users", "manager"),
        new("Players", "SubmittedByUserId", "Users", "utilisateur auteur"),
        new("PlayerMedia", "SubmittedByUserId", "Users", "utilisateur auteur"),
        new("SubmittedMatches", "ReviewedByUserId", "Users", "modérateur"),
        new("Users", "LinkedPlayerId", "Players", "joueur lié"),
    };

    private static void AddReferenceTriggers(SqliteConnection connection, SqliteTransaction transaction)
    {
        foreach (var link in Links)
        {
            if (!TableExists(connection, transaction, link.Table) || !TableExists(connection, transaction, link.ParentTable))
                continue;
            if (!ColumnExists(connection, transaction, link.Table, link.Column))
                continue;

            string name = $"{link.Table}_{link.Column}";
            string message = $"Référence invalide : {link.Label} introuvable ({link.Table}.{link.Column}).";

            Execute(connection, transaction, $"""
                -- Références orphelines existantes : remises à NULL (la colonne est facultative).
                UPDATE {link.Table} SET {link.Column} = NULL
                WHERE {link.Column} IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM {link.ParentTable} p WHERE p.Id = {link.Table}.{link.Column});

                CREATE TRIGGER IF NOT EXISTS TR_{name}_Insert
                BEFORE INSERT ON {link.Table}
                WHEN NEW.{link.Column} IS NOT NULL
                 AND NOT EXISTS (SELECT 1 FROM {link.ParentTable} p WHERE p.Id = NEW.{link.Column})
                BEGIN
                    SELECT RAISE(ABORT, '{message}');
                END;

                CREATE TRIGGER IF NOT EXISTS TR_{name}_Update
                BEFORE UPDATE OF {link.Column} ON {link.Table}
                WHEN NEW.{link.Column} IS NOT NULL
                 AND NOT EXISTS (SELECT 1 FROM {link.ParentTable} p WHERE p.Id = NEW.{link.Column})
                BEGIN
                    SELECT RAISE(ABORT, '{message}');
                END;

                CREATE TRIGGER IF NOT EXISTS TR_{name}_ParentDelete
                AFTER DELETE ON {link.ParentTable}
                BEGIN
                    UPDATE {link.Table} SET {link.Column} = NULL WHERE {link.Column} = OLD.Id;
                END;
                """);
        }
    }

    // ------------------------------------------- Notes révisées / suppression joueur

    private static void AddRatingRevisionCleanup(SqliteConnection connection, SqliteTransaction transaction)
    {
        // Sans ce déclencheur, la suppression en cascade des notes d'un joueur échoue
        // dès qu'une note en remplace une autre (SupersedesRatingId est en RESTRICT).
        Execute(connection, transaction, """
            CREATE TRIGGER IF NOT EXISTS TR_Players_Delete_DetachRatingRevisions
            BEFORE DELETE ON Players
            BEGIN
                UPDATE PlayerMatchRatings SET SupersedesRatingId = NULL
                WHERE PlayerId = OLD.Id AND SupersedesRatingId IS NOT NULL;
            END;
            """);
    }

    // --------------------------------------------------------------- E-mails

    private static void EnforceCaseInsensitiveEmail(SqliteConnection connection, SqliteTransaction transaction)
    {
        long duplicates = Scalar(connection, transaction, """
            SELECT COUNT(*) FROM (
                SELECT lower(trim(Email)) FROM Users GROUP BY lower(trim(Email)) HAVING COUNT(*) > 1);
            """);
        if (duplicates > 0)
        {
            throw new InvalidOperationException(
                $"{duplicates} adresse(s) e-mail existent en plusieurs exemplaires (casse différente). " +
                "Fusionnez ou renommez ces comptes avant de relancer l'application : migration 8 annulée.");
        }

        Execute(connection, transaction, """
            UPDATE Users SET Email = lower(trim(Email)) WHERE Email <> lower(trim(Email));
            CREATE UNIQUE INDEX IF NOT EXISTS UX_Users_Email_NoCase ON Users (Email COLLATE NOCASE);
            """);
    }

    // --------------------------------------------------------------- Sessions

    private static void HashAndPurgeSessions(SqliteConnection connection, SqliteTransaction transaction)
    {
        var plainTokens = new List<(string Id, string Token)>();
        using (var select = Command(connection, transaction,
            $"SELECT Id, SessionToken FROM UserSessions WHERE SessionToken NOT LIKE '{SessionTokenHashPrefix}%';"))
        using (var reader = select.ExecuteReader())
        {
            while (reader.Read())
                plainTokens.Add((reader.GetString(0), reader.GetString(1)));
        }

        foreach (var (id, token) in plainTokens)
        {
            using var update = Command(connection, transaction,
                "UPDATE UserSessions SET SessionToken = $hash WHERE Id = $id;");
            update.Parameters.AddWithValue("$hash", HashSessionToken(token));
            update.Parameters.AddWithValue("$id", id);
            update.ExecuteNonQuery();
        }

        string now = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        string purgeBefore = DateTimeOffset.UtcNow.AddDays(-ExpiredSessionRetentionDays)
            .ToString("O", CultureInfo.InvariantCulture);

        using (var revoke = Command(connection, transaction,
            "UPDATE UserSessions SET RevokedAt = ExpiresAt WHERE RevokedAt IS NULL AND ExpiresAt < $now;"))
        {
            revoke.Parameters.AddWithValue("$now", now);
            revoke.ExecuteNonQuery();
        }

        using (var purge = Command(connection, transaction,
            "DELETE FROM UserSessions WHERE ExpiresAt < $before;"))
        {
            purge.Parameters.AddWithValue("$before", purgeBefore);
            purge.ExecuteNonQuery();
        }

        Execute(connection, transaction, """
            CREATE UNIQUE INDEX IF NOT EXISTS UX_UserSessions_SessionToken ON UserSessions (SessionToken);
            CREATE INDEX IF NOT EXISTS IX_UserSessions_ExpiresAt ON UserSessions (ExpiresAt);
            """);
    }

    // ----------------------------------------------------------------- Médias

    /// <summary>
    /// Le dossier média par défaut est « Media » à côté du fichier de base
    /// (voir <c>App.MediaRoot</c>). Les chemins absolus qui y pointent deviennent relatifs.
    /// Les fichiers choisis ailleurs sur le disque gardent leur chemin absolu.
    /// </summary>
    private static void MakeMediaPathsRelative(SqliteConnection connection, SqliteTransaction transaction)
    {
        string? databaseFile = null;
        using (var list = Command(connection, transaction, "PRAGMA database_list;"))
        using (var reader = list.ExecuteReader())
        {
            while (reader.Read())
            {
                if (reader.GetString(1) == "main" && !reader.IsDBNull(2))
                    databaseFile = reader.GetString(2);
            }
        }
        if (string.IsNullOrWhiteSpace(databaseFile))
            return;

        string? directory = Path.GetDirectoryName(databaseFile);
        if (string.IsNullOrWhiteSpace(directory))
            return;
        string mediaRoot = Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.Combine(directory, "Media")));
        string prefix = mediaRoot + Path.DirectorySeparatorChar;

        var updates = new List<(string Id, string Path)>();
        using (var select = Command(connection, transaction, "SELECT Id, FilePath FROM PlayerMedia;"))
        using (var reader = select.ExecuteReader())
        {
            while (reader.Read())
            {
                string path = reader.GetString(1);
                if (!Path.IsPathRooted(path) || Uri.TryCreate(path, UriKind.Absolute, out var uri) && !uri.IsFile)
                    continue;
                string full = Path.GetFullPath(path);
                if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    updates.Add((reader.GetString(0), Path.GetRelativePath(mediaRoot, full)));
            }
        }

        foreach (var (id, relative) in updates)
        {
            using var update = Command(connection, transaction, "UPDATE PlayerMedia SET FilePath = $path WHERE Id = $id;");
            update.Parameters.AddWithValue("$path", relative);
            update.Parameters.AddWithValue("$id", id);
            update.ExecuteNonQuery();
        }
    }

    // --------------------------------------------------------------- Outils

    private static SqliteCommand Command(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        return command;
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = Command(connection, transaction, sql);
        command.ExecuteNonQuery();
    }

    private static long Scalar(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = Command(connection, transaction, sql);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }

    private static bool TableExists(SqliteConnection connection, SqliteTransaction transaction, string table)
    {
        using var command = Command(connection, transaction,
            "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = $name;");
        command.Parameters.AddWithValue("$name", table);
        return Convert.ToInt64(command.ExecuteScalar(), CultureInfo.InvariantCulture) > 0;
    }

    private static bool ColumnExists(SqliteConnection connection, SqliteTransaction transaction, string table, string column)
    {
        using var command = Command(connection, transaction, $"PRAGMA table_info({table});");
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}
