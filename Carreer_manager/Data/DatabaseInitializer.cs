using Carreer_manager.Auth.Security;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class DatabaseInitializer
{
    private readonly DbConnectionFactory _factory;
    private readonly MockDataSeeder _seeder;

    public DatabaseInitializer(
        DbConnectionFactory factory,
        UserRepository users,
        LeagueRepository leagues,
        ClubRepository clubs,
        CompetitionRepository competitions,
        IPasswordHasher hasher)
    {
        _factory = factory;
        _seeder = new MockDataSeeder(factory, users, leagues, clubs, competitions, hasher);
    }

    public string ConnectionString => _factory.Create().ConnectionString;

    public void Initialize() => InitializeAsync().GetAwaiter().GetResult();

    public async Task InitializeAsync(CancellationToken ct = default)
    {
        await CreateSchemaAsync(ct);
        await _seeder.SeedAsync(ct);
    }

    private async Task CreateSchemaAsync(CancellationToken ct)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);

        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            PRAGMA foreign_keys = ON;

            CREATE TABLE IF NOT EXISTS Leagues (
                Id TEXT PRIMARY KEY,
                Name TEXT NOT NULL,
                Country TEXT NOT NULL DEFAULT '',
                Tier INTEGER NOT NULL DEFAULT 1,
                LogoPath TEXT NULL,
                LogoUpdatedAt TEXT NULL
            );

            CREATE TABLE IF NOT EXISTS Clubs (
                Id TEXT PRIMARY KEY,
                LeagueId TEXT NULL,
                Name TEXT NOT NULL,
                Country TEXT NOT NULL DEFAULT '',
                City TEXT NOT NULL DEFAULT '',
                LogoPath TEXT NULL,
                LogoUpdatedAt TEXT NULL,
                CONSTRAINT FK_Clubs_Leagues FOREIGN KEY (LeagueId)
                    REFERENCES Leagues (Id) ON DELETE SET NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Clubs_LeagueId
                ON Clubs (LeagueId);

            CREATE TABLE IF NOT EXISTS Competitions (
                Id TEXT PRIMARY KEY,
                LeagueId TEXT NULL,
                Name TEXT NOT NULL,
                Season TEXT NOT NULL DEFAULT '2025-2026',
                Type INTEGER NOT NULL DEFAULT 0,
                Country TEXT NOT NULL DEFAULT '',
                StartDate TEXT NULL,
                EndDate TEXT NULL,
                IsActive INTEGER NOT NULL DEFAULT 1,
                LogoPath TEXT NULL,
                LogoUpdatedAt TEXT NULL,
                CONSTRAINT FK_Competitions_Leagues FOREIGN KEY (LeagueId)
                    REFERENCES Leagues (Id) ON DELETE SET NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Competitions_LeagueId
                ON Competitions (LeagueId);

            CREATE TABLE IF NOT EXISTS CompetitionClubs (
                CompetitionId TEXT NOT NULL,
                ClubId TEXT NOT NULL,
                PRIMARY KEY (CompetitionId, ClubId),
                CONSTRAINT FK_CompetitionClubs_Competitions FOREIGN KEY (CompetitionId)
                    REFERENCES Competitions (Id) ON DELETE CASCADE,
                CONSTRAINT FK_CompetitionClubs_Clubs FOREIGN KEY (ClubId)
                    REFERENCES Clubs (Id) ON DELETE CASCADE
            );

            CREATE TABLE IF NOT EXISTS Users (
                Id TEXT PRIMARY KEY,
                OrganizationId TEXT NULL,
                LinkedPlayerId TEXT NULL,
                FullName TEXT NOT NULL,
                Email TEXT NOT NULL COLLATE NOCASE,
                PasswordHash TEXT NOT NULL DEFAULT '',
                PhotoPath TEXT NULL,
                PhotoUpdatedAt TEXT NULL,
                Role INTEGER NOT NULL,
                Status INTEGER NOT NULL DEFAULT 0,
                IsActive INTEGER NOT NULL DEFAULT 1,
                CreatedAt TEXT NOT NULL,
                LastLoginAt TEXT NULL,
                EmailVerifiedAt TEXT NULL,
                CONSTRAINT FK_Users_Clubs FOREIGN KEY (OrganizationId)
                    REFERENCES Clubs (Id) ON DELETE SET NULL
            );

            CREATE UNIQUE INDEX IF NOT EXISTS IX_Users_Email
                ON Users (Email COLLATE NOCASE);

            CREATE TABLE IF NOT EXISTS UserClubs (
                UserId TEXT NOT NULL,
                ClubId TEXT NOT NULL,
                IsPrimary INTEGER NOT NULL DEFAULT 0,
                AssignedAt TEXT NOT NULL,
                PRIMARY KEY (UserId, ClubId),
                CONSTRAINT FK_UserClubs_Users FOREIGN KEY (UserId)
                    REFERENCES Users (Id) ON DELETE CASCADE,
                CONSTRAINT FK_UserClubs_Clubs FOREIGN KEY (ClubId)
                    REFERENCES Clubs (Id) ON DELETE CASCADE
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
                CONSTRAINT FK_UserSessions_Users FOREIGN KEY (UserId)
                    REFERENCES Users (Id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS IX_UserSessions_UserId
                ON UserSessions (UserId);

            CREATE TABLE IF NOT EXISTS Players (
                Id TEXT PRIMARY KEY,
                ClubId TEXT NULL,
                FullName TEXT NOT NULL,
                BirthDate TEXT NOT NULL,
                PrimaryPosition TEXT NOT NULL,
                StrongFoot TEXT NOT NULL DEFAULT 'Right',
                CurrentClub TEXT NOT NULL DEFAULT '',
                PhotoPath TEXT NULL,
                PhotoUpdatedAt TEXT NULL,
                Status INTEGER NOT NULL DEFAULT 0,
                CONSTRAINT FK_Players_Clubs FOREIGN KEY (ClubId)
                    REFERENCES Clubs (Id) ON DELETE SET NULL
            );

            CREATE INDEX IF NOT EXISTS IX_Players_ClubId
                ON Players (ClubId);

            CREATE TABLE IF NOT EXISTS PlayerSeasonStats (
                Id TEXT PRIMARY KEY,
                PlayerId TEXT NOT NULL,
                Season TEXT NOT NULL,
                Competition TEXT NOT NULL,
                MatchesPlayed INTEGER NOT NULL DEFAULT 0,
                MinutesPlayed INTEGER NOT NULL DEFAULT 0,
                Goals INTEGER NOT NULL DEFAULT 0,
                Assists INTEGER NOT NULL DEFAULT 0,
                ProgressivePasses INTEGER NOT NULL DEFAULT 0,
                PassCompletionRate REAL NOT NULL DEFAULT 0.0,
                ExpectedGoals REAL NOT NULL DEFAULT 0.0,
                DistanceKm REAL NOT NULL DEFAULT 0.0,
                UpdatedAt TEXT NOT NULL,
                CONSTRAINT FK_PlayerSeasonStats_Players FOREIGN KEY (PlayerId)
                    REFERENCES Players (Id) ON DELETE CASCADE,
                CONSTRAINT UQ_PlayerSeasonStats_Player_Season_Comp UNIQUE (PlayerId, Season, Competition)
            );

            CREATE INDEX IF NOT EXISTS IX_PlayerSeasonStats_PlayerId
                ON PlayerSeasonStats (PlayerId);

            CREATE TABLE IF NOT EXISTS MatchPerformances (
                Id TEXT PRIMARY KEY,
                PlayerId TEXT NOT NULL,
                MatchDate TEXT NOT NULL,
                Opponent TEXT NOT NULL DEFAULT '',
                MinutesPlayed INTEGER NOT NULL DEFAULT 0,
                Goals INTEGER NOT NULL DEFAULT 0,
                Assists INTEGER NOT NULL DEFAULT 0,
                ProgressivePasses INTEGER NOT NULL DEFAULT 0,
                ExpectedGoals REAL NOT NULL DEFAULT 0.0,
                DistanceKm REAL NOT NULL DEFAULT 0.0,
                CONSTRAINT FK_MatchPerformances_Players FOREIGN KEY (PlayerId)
                    REFERENCES Players (Id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS IX_MatchPerformances_PlayerId
                ON MatchPerformances (PlayerId);

            CREATE TABLE IF NOT EXISTS PitchEvents (
                Id TEXT PRIMARY KEY,
                MatchPerformanceId TEXT NOT NULL,
                Type INTEGER NOT NULL,
                StartX REAL NOT NULL,
                StartY REAL NOT NULL,
                EndX REAL NOT NULL,
                EndY REAL NOT NULL,
                VideoTimestampSec INTEGER NOT NULL DEFAULT 0,
                CONSTRAINT FK_PitchEvents_MatchPerformances FOREIGN KEY (MatchPerformanceId)
                    REFERENCES MatchPerformances (Id) ON DELETE CASCADE
            );

            CREATE INDEX IF NOT EXISTS IX_PitchEvents_MatchPerformanceId
                ON PitchEvents (MatchPerformanceId);

            CREATE TABLE IF NOT EXISTS ScoutingReports (
                Id TEXT PRIMARY KEY,
                PlayerId TEXT NOT NULL,
                AuthorId TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                TechnicalRating INTEGER NOT NULL,
                TacticalRating INTEGER NOT NULL,
                PhysicalRating INTEGER NOT NULL,
                MentalRating INTEGER NOT NULL,
                QualitativeNotes TEXT NOT NULL DEFAULT '',
                CONSTRAINT FK_ScoutingReports_Players FOREIGN KEY (PlayerId)
                    REFERENCES Players (Id) ON DELETE CASCADE,
                CONSTRAINT FK_ScoutingReports_Users FOREIGN KEY (AuthorId)
                    REFERENCES Users (Id) ON DELETE RESTRICT
            );

            CREATE INDEX IF NOT EXISTS IX_ScoutingReports_PlayerId
                ON ScoutingReports (PlayerId);

            CREATE TABLE IF NOT EXISTS DataAuditTickets (
                Id TEXT PRIMARY KEY,
                AssignedAdminId TEXT NULL,
                TargetEntity TEXT NOT NULL,
                TargetId TEXT NOT NULL,
                AnomalyDescription TEXT NOT NULL,
                Status INTEGER NOT NULL DEFAULT 0,
                CreatedAt TEXT NOT NULL,
                CONSTRAINT FK_DataAuditTickets_Users FOREIGN KEY (AssignedAdminId)
                    REFERENCES Users (Id) ON DELETE SET NULL
            );
            """;
        await cmd.ExecuteNonQueryAsync(ct);

        // Migrations incrémentales si la base existait déjà
        await EnsureColumnExistsAsync(conn, "Users", "PasswordHash", "TEXT NOT NULL DEFAULT ''", ct);
        await EnsureColumnExistsAsync(conn, "Users", "Status", "INTEGER NOT NULL DEFAULT 1", ct);
        await EnsureColumnExistsAsync(conn, "Users", "IsActive", "INTEGER NOT NULL DEFAULT 1", ct);
        await EnsureColumnExistsAsync(conn, "Users", "CreatedAt", "TEXT NOT NULL DEFAULT '2026-01-01T00:00:00Z'", ct);
        await EnsureColumnExistsAsync(conn, "Users", "LastLoginAt", "TEXT NULL", ct);
        await EnsureColumnExistsAsync(conn, "Users", "EmailVerifiedAt", "TEXT NULL", ct);
        await EnsureColumnExistsAsync(conn, "Users", "PhotoPath", "TEXT NULL", ct);
        await EnsureColumnExistsAsync(conn, "Users", "PhotoUpdatedAt", "TEXT NULL", ct);
        await EnsureColumnExistsAsync(conn, "Players", "ClubId", "TEXT NULL", ct);
        await EnsureColumnExistsAsync(conn, "Players", "PhotoPath", "TEXT NULL", ct);
        await EnsureColumnExistsAsync(conn, "Players", "PhotoUpdatedAt", "TEXT NULL", ct);

        System.Diagnostics.Debug.WriteLine("[DB] Schéma complet vérifié.");
    }

    private static async Task EnsureColumnExistsAsync(
        SqliteConnection connection,
        string tableName,
        string columnName,
        string columnDefinition,
        CancellationToken ct)
    {
        using var pragmaCmd = connection.CreateCommand();
        pragmaCmd.CommandText = $"PRAGMA table_info({tableName});";
        using var reader = await pragmaCmd.ExecuteReaderAsync(ct);
        while (await reader.ReadAsync(ct))
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        using var alterCmd = connection.CreateCommand();
        alterCmd.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
        await alterCmd.ExecuteNonQueryAsync(ct);
    }
}
