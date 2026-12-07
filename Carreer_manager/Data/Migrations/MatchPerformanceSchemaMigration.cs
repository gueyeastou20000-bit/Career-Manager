using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>
/// Migration 2 — module Match &amp; Performance Analysis (membre 4).
/// Ajoute les matchs, le fil des événements, les statistiques collectives
/// et les évaluations subjectives ; enrichit MatchPerformances et PitchEvents
/// (ajouts de colonnes uniquement, aucune donnée existante n'est supprimée).
/// Aucune table d'un autre module n'est modifiée : Leagues, Clubs, Players
/// et Users sont seulement référencées par des clés étrangères.
/// </summary>
public sealed class MatchPerformanceSchemaMigration : IDatabaseMigration
{
    public int Version => 3;

    public string Description =>
        "Module matchs : Matches, MatchEvents, MatchTeamStats, PlayerMatchRatings";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        Execute(connection, transaction, """
            CREATE TABLE IF NOT EXISTS Matches (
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
                CONSTRAINT FK_Matches_Leagues FOREIGN KEY (CompetitionId)
                    REFERENCES Leagues (Id) ON DELETE RESTRICT,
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

            CREATE INDEX IF NOT EXISTS IX_Matches_Competition_Season
                ON Matches (CompetitionId, Season);
            CREATE INDEX IF NOT EXISTS IX_Matches_HomeClubId ON Matches (HomeClubId);
            CREATE INDEX IF NOT EXISTS IX_Matches_AwayClubId ON Matches (AwayClubId);
            CREATE INDEX IF NOT EXISTS IX_Matches_KickoffAt ON Matches (KickoffAt);

            CREATE TABLE IF NOT EXISTS MatchTeamStats (
                Id TEXT PRIMARY KEY,
                MatchId TEXT NOT NULL,
                Side INTEGER NOT NULL,
                PossessionPct REAL NULL,
                Shots INTEGER NULL,
                ShotsOnTarget INTEGER NULL,
                Corners INTEGER NULL,
                Fouls INTEGER NULL,
                PassesCompleted INTEGER NULL,
                PassesAttempted INTEGER NULL,
                DuelsWon INTEGER NULL,
                UpdatedAt TEXT NOT NULL,
                CONSTRAINT FK_MatchTeamStats_Matches FOREIGN KEY (MatchId)
                    REFERENCES Matches (Id) ON DELETE CASCADE,
                CONSTRAINT UQ_MatchTeamStats_Match_Side UNIQUE (MatchId, Side),
                CONSTRAINT CK_MatchTeamStats_Side CHECK (Side IN (0, 1)),
                CONSTRAINT CK_MatchTeamStats_Possession CHECK (
                    PossessionPct IS NULL OR (PossessionPct >= 0 AND PossessionPct <= 100))
            );

            CREATE TABLE IF NOT EXISTS MatchEvents (
                Id TEXT PRIMARY KEY,
                MatchId TEXT NOT NULL,
                Type INTEGER NOT NULL,
                Side INTEGER NULL,
                PlayerId TEXT NULL,
                RelatedPlayerId TEXT NULL,
                Minute INTEGER NOT NULL,
                AddedTime INTEGER NOT NULL DEFAULT 0,
                Sequence INTEGER NOT NULL,
                PitchX REAL NULL,
                PitchY REAL NULL,
                Description TEXT NOT NULL DEFAULT '',
                CreatedAt TEXT NOT NULL,
                CONSTRAINT FK_MatchEvents_Matches FOREIGN KEY (MatchId)
                    REFERENCES Matches (Id) ON DELETE CASCADE,
                CONSTRAINT FK_MatchEvents_Player FOREIGN KEY (PlayerId)
                    REFERENCES Players (Id) ON DELETE SET NULL,
                CONSTRAINT FK_MatchEvents_RelatedPlayer FOREIGN KEY (RelatedPlayerId)
                    REFERENCES Players (Id) ON DELETE SET NULL,
                CONSTRAINT UQ_MatchEvents_Match_Sequence UNIQUE (MatchId, Sequence),
                CONSTRAINT CK_MatchEvents_Side CHECK (Side IS NULL OR Side IN (0, 1)),
                CONSTRAINT CK_MatchEvents_Minute CHECK (Minute >= 0 AND AddedTime >= 0)
            );

            CREATE INDEX IF NOT EXISTS IX_MatchEvents_Match_Chronology
                ON MatchEvents (MatchId, Minute, AddedTime, Sequence);
            CREATE INDEX IF NOT EXISTS IX_MatchEvents_PlayerId ON MatchEvents (PlayerId);

            CREATE TABLE IF NOT EXISTS PlayerMatchRatings (
                Id TEXT PRIMARY KEY,
                MatchId TEXT NOT NULL,
                PlayerId TEXT NOT NULL,
                AuthorId TEXT NOT NULL,
                AuthorRole INTEGER NOT NULL,
                EvaluatedAt TEXT NOT NULL,
                Technical REAL NOT NULL,
                Tactical REAL NOT NULL,
                Physical REAL NOT NULL,
                Mental REAL NOT NULL,
                Collective REAL NOT NULL,
                Overall REAL NOT NULL,
                OverallMethod INTEGER NOT NULL DEFAULT 0,
                Comment TEXT NOT NULL DEFAULT '',
                Observations TEXT NOT NULL DEFAULT '',
                SupersedesRatingId TEXT NULL,
                CONSTRAINT FK_PlayerMatchRatings_Matches FOREIGN KEY (MatchId)
                    REFERENCES Matches (Id) ON DELETE RESTRICT,
                CONSTRAINT FK_PlayerMatchRatings_Players FOREIGN KEY (PlayerId)
                    REFERENCES Players (Id) ON DELETE CASCADE,
                CONSTRAINT FK_PlayerMatchRatings_Users FOREIGN KEY (AuthorId)
                    REFERENCES Users (Id) ON DELETE RESTRICT,
                CONSTRAINT FK_PlayerMatchRatings_Supersedes FOREIGN KEY (SupersedesRatingId)
                    REFERENCES PlayerMatchRatings (Id) ON DELETE RESTRICT,
                CONSTRAINT CK_PlayerMatchRatings_Range CHECK (
                    Technical BETWEEN 0 AND 10 AND Tactical BETWEEN 0 AND 10 AND
                    Physical BETWEEN 0 AND 10 AND Mental BETWEEN 0 AND 10 AND
                    Collective BETWEEN 0 AND 10 AND Overall BETWEEN 0 AND 10)
            );

            CREATE INDEX IF NOT EXISTS IX_PlayerMatchRatings_MatchId
                ON PlayerMatchRatings (MatchId);
            CREATE INDEX IF NOT EXISTS IX_PlayerMatchRatings_PlayerId
                ON PlayerMatchRatings (PlayerId, EvaluatedAt);
            """);

        // --- MatchPerformances : rattachement au match, composition, statistiques détaillées.
        // MatchId reste nullable pour conserver les performances historiques sans match.
        AddColumn(connection, transaction, "MatchPerformances", "MatchId",
            "TEXT NULL REFERENCES Matches (Id) ON DELETE CASCADE");
        AddColumn(connection, transaction, "MatchPerformances", "TeamSide", "INTEGER NULL");
        AddColumn(connection, transaction, "MatchPerformances", "IsStarter", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "Position", "TEXT NOT NULL DEFAULT ''");
        AddColumn(connection, transaction, "MatchPerformances", "ShirtNumber", "INTEGER NULL");
        AddColumn(connection, transaction, "MatchPerformances", "FormationX", "REAL NULL");
        AddColumn(connection, transaction, "MatchPerformances", "FormationY", "REAL NULL");
        AddColumn(connection, transaction, "MatchPerformances", "Shots", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "ShotsOnTarget", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "PassesCompleted", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "PassesAttempted", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "Interceptions", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "Tackles", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "DuelsWon", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "DuelsTotal", "INTEGER NOT NULL DEFAULT 0");
        // Les colonnes historiques ExpectedGoals et DistanceKm sont NOT NULL DEFAULT 0 :
        // ces indicateurs distinguent « 0 mesuré » de « donnée non disponible ».
        AddColumn(connection, transaction, "MatchPerformances", "HasExpectedGoals", "INTEGER NOT NULL DEFAULT 0");
        AddColumn(connection, transaction, "MatchPerformances", "HasDistance", "INTEGER NOT NULL DEFAULT 0");

        Execute(connection, transaction, """
            UPDATE MatchPerformances
            SET HasExpectedGoals = CASE WHEN ExpectedGoals > 0 THEN 1 ELSE 0 END,
                HasDistance = CASE WHEN DistanceKm > 0 THEN 1 ELSE 0 END;

            CREATE INDEX IF NOT EXISTS IX_MatchPerformances_MatchId
                ON MatchPerformances (MatchId);

            CREATE UNIQUE INDEX IF NOT EXISTS UX_MatchPerformances_Match_Player
                ON MatchPerformances (MatchId, PlayerId)
                WHERE MatchId IS NOT NULL;
            """);

        // --- PitchEvents : minute, réussite et xG de l'action.
        AddColumn(connection, transaction, "PitchEvents", "Minute", "INTEGER NULL");
        AddColumn(connection, transaction, "PitchEvents", "IsSuccessful", "INTEGER NULL");
        AddColumn(connection, transaction, "PitchEvents", "ExpectedGoals", "REAL NULL");
    }

    private static void Execute(
        SqliteConnection connection, SqliteTransaction transaction, string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static void AddColumn(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName,
        string columnName,
        string columnDefinition)
    {
        using (var pragma = connection.CreateCommand())
        {
            pragma.Transaction = transaction;
            pragma.CommandText = $"PRAGMA table_info({tableName});";
            using var reader = pragma.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), columnName, StringComparison.OrdinalIgnoreCase))
                    return;
            }
        }

        Execute(connection, transaction,
            $"ALTER TABLE {tableName} ADD COLUMN {columnName} {columnDefinition};");
    }
}
