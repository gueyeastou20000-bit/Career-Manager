using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class DatabaseInitializer
{
    private readonly string _databasePath;

    public DatabaseInitializer(string? databasePath = null)
    {
        if (!string.IsNullOrWhiteSpace(databasePath))
        {
            _databasePath = databasePath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string folder = Path.Combine(appData, "Carreer_manager");
            Directory.CreateDirectory(folder);
            _databasePath = Path.Combine(folder, "career_manager.db");
        }
    }

    public string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = _databasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Cache = SqliteCacheMode.Shared
    }.ToString();

    public void Initialize()
    {
        using var connection = new SqliteConnection(ConnectionString);
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = """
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

            CREATE TABLE IF NOT EXISTS Users (
                Id TEXT PRIMARY KEY,
                OrganizationId TEXT NULL,
                LinkedPlayerId TEXT NULL,
                FullName TEXT NOT NULL,
                Email TEXT NOT NULL UNIQUE,
                PhotoPath TEXT NULL,
                PhotoUpdatedAt TEXT NULL,
                Role INTEGER NOT NULL,
                IsActive INTEGER NOT NULL DEFAULT 1
            );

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
        command.ExecuteNonQuery();

        EnsureColumnExists(connection, "Users", "PhotoPath", "TEXT NULL");
        EnsureColumnExists(connection, "Users", "PhotoUpdatedAt", "TEXT NULL");
        EnsureColumnExists(connection, "Players", "ClubId", "TEXT NULL");
        EnsureColumnExists(connection, "Players", "PhotoPath", "TEXT NULL");
        EnsureColumnExists(connection, "Players", "PhotoUpdatedAt", "TEXT NULL");
    }

    private static void EnsureColumnExists(
        SqliteConnection connection,
        string tableName,
        string columnName,
        string columnDefinition)
    {
        using var pragmaCmd = connection.CreateCommand();
        pragmaCmd.CommandText = $"PRAGMA table_info({tableName});";
        using var reader = pragmaCmd.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        using var alterCmd = connection.CreateCommand();
        alterCmd.CommandText = $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};";
        alterCmd.ExecuteNonQuery();
    }
}
