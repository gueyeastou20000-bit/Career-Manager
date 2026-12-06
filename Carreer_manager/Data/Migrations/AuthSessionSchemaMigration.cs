using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>Migration 3: additive M3 authentication/session schema.</summary>
public sealed class AuthSessionSchemaMigration : IDatabaseMigration
{
    public int Version => 3;
    public string Description => "Socle M3 : comptes, sessions et rattachements";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        AddColumn(connection, transaction, "Users", "PasswordHash", "TEXT NOT NULL DEFAULT ''");
        AddColumn(connection, transaction, "Users", "Status", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "Users", "CreatedAt", "TEXT NOT NULL DEFAULT '1970-01-01T00:00:00.0000000+00:00'");
        AddColumn(connection, transaction, "Users", "LastLoginAt", "TEXT NULL");
        AddColumn(connection, transaction, "Users", "EmailVerifiedAt", "TEXT NULL");
        AddColumn(connection, transaction, "Users", "M3Role", "INTEGER NULL");
        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS UserClubs (
                UserId TEXT NOT NULL,
                ClubId TEXT NOT NULL,
                IsPrimary INTEGER NOT NULL DEFAULT 0,
                AssignedAt TEXT NOT NULL,
                PRIMARY KEY (UserId, ClubId),
                FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
                FOREIGN KEY (ClubId) REFERENCES Clubs(Id) ON DELETE CASCADE
            );
            CREATE TABLE IF NOT EXISTS UserSessions (
                Id TEXT PRIMARY KEY,
                UserId TEXT NOT NULL,
                SessionToken TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                ExpiresAt TEXT NOT NULL,
                LastActivityAt TEXT NOT NULL,
                RevokedAt TEXT NULL,
                DeviceName TEXT NOT NULL DEFAULT '',
                FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS IX_UserSessions_UserId ON UserSessions(UserId);
            CREATE TABLE IF NOT EXISTS Competitions (
                Id TEXT PRIMARY KEY,
                LeagueId TEXT NULL,
                Name TEXT NOT NULL,
                Season TEXT NOT NULL DEFAULT '',
                Type INTEGER NOT NULL DEFAULT 0,
                Country TEXT NOT NULL DEFAULT '',
                StartDate TEXT NULL,
                EndDate TEXT NULL,
                IsActive INTEGER NOT NULL DEFAULT 1,
                FOREIGN KEY (LeagueId) REFERENCES Leagues(Id) ON DELETE SET NULL
            );
            CREATE INDEX IF NOT EXISTS IX_Competitions_LeagueId ON Competitions(LeagueId);
            CREATE TABLE IF NOT EXISTS CompetitionClubs (
                CompetitionId TEXT NOT NULL,
                ClubId TEXT NOT NULL,
                PRIMARY KEY (CompetitionId, ClubId),
                FOREIGN KEY (CompetitionId) REFERENCES Competitions(Id) ON DELETE CASCADE,
                FOREIGN KEY (ClubId) REFERENCES Clubs(Id) ON DELETE CASCADE
            );
        """);
    }

    private static void Execute(SqliteConnection c, SqliteTransaction t, string sql) { using var cmd = c.CreateCommand(); cmd.Transaction = t; cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
    private static void AddColumn(SqliteConnection c, SqliteTransaction t, string table, string column, string definition)
    {
        using var check = c.CreateCommand(); check.Transaction = t; check.CommandText = $"PRAGMA table_info({table})"; using var r = check.ExecuteReader(); while (r.Read()) if (string.Equals(r.GetString(1), column, StringComparison.OrdinalIgnoreCase)) return;
        using var alter = c.CreateCommand(); alter.Transaction = t; alter.CommandText = $"ALTER TABLE {table} ADD COLUMN {column} {definition}"; alter.ExecuteNonQuery();
    }
}
