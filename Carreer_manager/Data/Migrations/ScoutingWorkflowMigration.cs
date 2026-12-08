using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>
/// Migration 7 : relation Manager-Scout (accords), dossiers de scouting enrichis,
/// niveau des joueurs (pro / semi-pro / amateur) et validation des contenus soumis.
/// </summary>
public sealed class ScoutingWorkflowMigration : IDatabaseMigration
{
    public int Version => 7;
    public string Description => "Accords Manager-Scout, dossiers joueurs et validation des contenus";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS ScoutEngagements (
                Id TEXT PRIMARY KEY,
                ManagerId TEXT NOT NULL,
                ScoutId TEXT NOT NULL,
                Mission TEXT NOT NULL DEFAULT '',
                ContractTerms TEXT NOT NULL DEFAULT '',
                WhatsAppContact TEXT NOT NULL DEFAULT '',
                Status INTEGER NOT NULL DEFAULT 0 CHECK (Status BETWEEN 0 AND 3),
                CreatedAt TEXT NOT NULL,
                RespondedAt TEXT NULL,
                FOREIGN KEY (ManagerId) REFERENCES Users(Id) ON DELETE CASCADE,
                FOREIGN KEY (ScoutId) REFERENCES Users(Id) ON DELETE CASCADE,
                CHECK (ManagerId <> ScoutId)
            );
            CREATE INDEX IF NOT EXISTS IX_ScoutEngagements_Manager ON ScoutEngagements(ManagerId, Status);
            CREATE INDEX IF NOT EXISTS IX_ScoutEngagements_Scout ON ScoutEngagements(ScoutId, Status);

            CREATE TABLE IF NOT EXISTS SubmittedMatches (
                Id TEXT PRIMARY KEY,
                PlayerId TEXT NOT NULL,
                SubmittedByUserId TEXT NOT NULL,
                CompetitionLabel TEXT NOT NULL DEFAULT '',
                HomeTeam TEXT NOT NULL,
                AwayTeam TEXT NOT NULL,
                HomeScore INTEGER NOT NULL CHECK (HomeScore >= 0),
                AwayScore INTEGER NOT NULL CHECK (AwayScore >= 0),
                PlayedOn TEXT NOT NULL,
                MinutesPlayed INTEGER NOT NULL DEFAULT 0 CHECK (MinutesPlayed BETWEEN 0 AND 130),
                Goals INTEGER NOT NULL DEFAULT 0 CHECK (Goals >= 0),
                Assists INTEGER NOT NULL DEFAULT 0 CHECK (Assists >= 0),
                Notes TEXT NOT NULL DEFAULT '',
                Status INTEGER NOT NULL DEFAULT 0,
                ReviewedByUserId TEXT NULL,
                ReviewedAt TEXT NULL,
                ReviewComment TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL,
                FOREIGN KEY (PlayerId) REFERENCES Players(Id) ON DELETE CASCADE,
                FOREIGN KEY (SubmittedByUserId) REFERENCES Users(Id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS IX_SubmittedMatches_Status ON SubmittedMatches(Status, CreatedAt);
            CREATE INDEX IF NOT EXISTS IX_SubmittedMatches_Player ON SubmittedMatches(PlayerId);
            """);

        AddColumn(connection, transaction, "ScoutingReports", "EngagementId", "TEXT NULL");
        AddColumn(connection, transaction, "ScoutingReports", "ManagerId", "TEXT NULL");
        AddColumn(connection, transaction, "ScoutingReports", "Title", "TEXT NOT NULL DEFAULT ''");
        AddColumn(connection, transaction, "ScoutingReports", "Strengths", "TEXT NOT NULL DEFAULT ''");
        AddColumn(connection, transaction, "ScoutingReports", "Weaknesses", "TEXT NOT NULL DEFAULT ''");
        AddColumn(connection, transaction, "ScoutingReports", "VideoAnalysis", "TEXT NOT NULL DEFAULT ''");
        AddColumn(connection, transaction, "ScoutingReports", "StatsSnapshot", "TEXT NOT NULL DEFAULT ''");
        AddColumn(connection, transaction, "ScoutingReports", "Verdict", "INTEGER NOT NULL DEFAULT 1");
        AddColumn(connection, transaction, "ScoutingReports", "ReportStatus", "INTEGER NOT NULL DEFAULT 1");
        AddColumn(connection, transaction, "ScoutingReports", "SentAt", "TEXT NULL");
        AddColumn(connection, transaction, "ScoutingReports", "ManagerFeedback", "TEXT NOT NULL DEFAULT ''");

        AddColumn(connection, transaction, "Players", "Level", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "Players", "SubmittedByUserId", "TEXT NULL");

        // Les médias existants (ajoutés par un Manager) sont considérés comme vérifiés.
        AddColumn(connection, transaction, "PlayerMedia", "Status", "INTEGER NOT NULL DEFAULT 1");
        AddColumn(connection, transaction, "PlayerMedia", "SubmittedByUserId", "TEXT NULL");
        AddColumn(connection, transaction, "PlayerMedia", "Title", "TEXT NOT NULL DEFAULT ''");

        Execute(connection, transaction, """
            CREATE INDEX IF NOT EXISTS IX_ScoutingReports_Manager ON ScoutingReports(ManagerId, ReportStatus);
            CREATE INDEX IF NOT EXISTS IX_ScoutingReports_Author ON ScoutingReports(AuthorId);
            CREATE INDEX IF NOT EXISTS IX_PlayerMedia_Status ON PlayerMedia(Status, MediaType);
            """);
    }

    private static void Execute(SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void AddColumn(SqliteConnection connection, SqliteTransaction transaction,
        string table, string column, string definition)
    {
        using (var pragma = connection.CreateCommand())
        {
            pragma.Transaction = transaction;
            pragma.CommandText = $"PRAGMA table_info({table});";
            using var reader = pragma.ExecuteReader();
            while (reader.Read())
                if (string.Equals(reader.GetString(1), column, StringComparison.OrdinalIgnoreCase))
                    return;
        }
        Execute(connection, transaction, $"ALTER TABLE {table} ADD COLUMN {column} {definition};");
    }
}
