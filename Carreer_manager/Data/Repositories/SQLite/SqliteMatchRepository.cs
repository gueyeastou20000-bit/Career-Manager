using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using static Carreer_manager.Data.Repositories.SQLite.MatchSqliteValues;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite des matchs et des statistiques collectives.
/// </summary>
public sealed class SqliteMatchRepository : IMatchRepository
{
    private const string MatchColumns = """
        Id, CompetitionId, Season, Round, HomeClubId, AwayClubId,
        HomeTeamName, AwayTeamName, KickoffAt, Stadium, Status,
        HomeScore, AwayScore, HomeFormation, AwayFormation, Notes,
        CreatedAt, UpdatedAt
        """;

    private const string TeamStatsColumns = """
        Id, MatchId, Side, PossessionPct, Shots, ShotsOnTarget, Corners,
        Fouls, PassesCompleted, PassesAttempted, DuelsWon, UpdatedAt
        """;

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqliteMatchRepository(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public Match? GetById(Guid id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {MatchColumns} FROM Matches WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", Id(id));
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadMatch(reader) : null;
    }

    public IReadOnlyList<Match> Search(MatchSearchCriteria criteria)
    {
        ArgumentNullException.ThrowIfNull(criteria);

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        var conditions = new List<string>();

        if (criteria.CompetitionId.HasValue)
        {
            conditions.Add("CompetitionId = $competitionId");
            command.Parameters.AddWithValue("$competitionId", Id(criteria.CompetitionId.Value));
        }

        if (!string.IsNullOrWhiteSpace(criteria.Season))
        {
            conditions.Add("Season = $season");
            command.Parameters.AddWithValue("$season", criteria.Season.Trim());
        }

        if (criteria.ClubId.HasValue)
        {
            conditions.Add("(HomeClubId = $clubId OR AwayClubId = $clubId)");
            command.Parameters.AddWithValue("$clubId", Id(criteria.ClubId.Value));
        }

        if (!string.IsNullOrWhiteSpace(criteria.TeamName))
        {
            conditions.Add("(HomeTeamName LIKE $team ESCAPE '\\' OR AwayTeamName LIKE $team ESCAPE '\\')");
            command.Parameters.AddWithValue("$team", $"%{EscapeLike(criteria.TeamName)}%");
        }

        if (criteria.From.HasValue)
        {
            conditions.Add("KickoffAt >= $from");
            command.Parameters.AddWithValue("$from", Date(criteria.From.Value));
        }

        if (criteria.To.HasValue)
        {
            conditions.Add("KickoffAt < $to");
            command.Parameters.AddWithValue("$to", Date(criteria.To.Value));
        }

        if (criteria.Status.HasValue)
        {
            conditions.Add("Status = $status");
            command.Parameters.AddWithValue("$status", (int)criteria.Status.Value);
        }

        string where = conditions.Count == 0 ? string.Empty : "WHERE " + string.Join(" AND ", conditions);
        command.CommandText = $"SELECT {MatchColumns} FROM Matches {where} ORDER BY KickoffAt DESC, Id;";

        var matches = new List<Match>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            matches.Add(ReadMatch(reader));
        return matches;
    }

    public IReadOnlyList<string> GetSeasons()
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT Season FROM Matches ORDER BY Season DESC;";
        var seasons = new List<string>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            seasons.Add(reader.GetString(0));
        return seasons;
    }

    public void Add(Match match)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        Insert(connection, null, match);
    }

    public void Update(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        RequireId(match.Id, "du match");

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE Matches
            SET CompetitionId = $competitionId, Season = $season, Round = $round,
                HomeClubId = $homeClubId, AwayClubId = $awayClubId,
                HomeTeamName = $homeTeamName, AwayTeamName = $awayTeamName,
                KickoffAt = $kickoffAt, Stadium = $stadium, Status = $status,
                HomeScore = $homeScore, AwayScore = $awayScore,
                HomeFormation = $homeFormation, AwayFormation = $awayFormation,
                Notes = $notes, UpdatedAt = $updatedAt
            WHERE Id = $id;
            """;
        AddMatchParameters(command, match);

        if (command.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException($"Aucun match trouvé avec l'identifiant {match.Id}.");
    }

    public bool Delete(Guid id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Matches WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", Id(id));
        return command.ExecuteNonQuery() > 0;
    }

    public IReadOnlyList<MatchTeamStats> GetTeamStats(Guid matchId)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {TeamStatsColumns} FROM MatchTeamStats WHERE MatchId = $matchId ORDER BY Side;";
        command.Parameters.AddWithValue("$matchId", Id(matchId));

        var stats = new List<MatchTeamStats>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            stats.Add(new MatchTeamStats
            {
                Id = ReadGuid(reader, 0),
                MatchId = ReadGuid(reader, 1),
                Side = ReadEnum<TeamSide>(reader, 2),
                PossessionPct = ReadNullableDouble(reader, 3),
                Shots = ReadNullableInt(reader, 4),
                ShotsOnTarget = ReadNullableInt(reader, 5),
                Corners = ReadNullableInt(reader, 6),
                Fouls = ReadNullableInt(reader, 7),
                PassesCompleted = ReadNullableInt(reader, 8),
                PassesAttempted = ReadNullableInt(reader, 9),
                DuelsWon = ReadNullableInt(reader, 10),
                UpdatedAt = ReadDate(reader, 11)
            });
        }
        return stats;
    }

    public void UpsertTeamStats(MatchTeamStats stats)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        UpsertTeamStats(connection, null, stats);
    }

    internal static void Insert(SqliteConnection connection, SqliteTransaction? transaction, Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        RequireId(match.Id, "du match");

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            INSERT INTO Matches ({MatchColumns})
            VALUES ($id, $competitionId, $season, $round, $homeClubId, $awayClubId,
                    $homeTeamName, $awayTeamName, $kickoffAt, $stadium, $status,
                    $homeScore, $awayScore, $homeFormation, $awayFormation, $notes,
                    $createdAt, $updatedAt);
            """;
        AddMatchParameters(command, match);
        command.Parameters.AddWithValue("$createdAt", Date(match.CreatedAt));
        command.ExecuteNonQuery();
    }

    internal static void UpsertTeamStats(
        SqliteConnection connection, SqliteTransaction? transaction, MatchTeamStats stats)
    {
        ArgumentNullException.ThrowIfNull(stats);
        RequireId(stats.MatchId, "du match");

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            INSERT INTO MatchTeamStats ({TeamStatsColumns})
            VALUES ($id, $matchId, $side, $possession, $shots, $shotsOnTarget, $corners,
                    $fouls, $passesCompleted, $passesAttempted, $duelsWon, $updatedAt)
            ON CONFLICT (MatchId, Side) DO UPDATE SET
                PossessionPct = excluded.PossessionPct,
                Shots = excluded.Shots,
                ShotsOnTarget = excluded.ShotsOnTarget,
                Corners = excluded.Corners,
                Fouls = excluded.Fouls,
                PassesCompleted = excluded.PassesCompleted,
                PassesAttempted = excluded.PassesAttempted,
                DuelsWon = excluded.DuelsWon,
                UpdatedAt = excluded.UpdatedAt;
            """;
        command.Parameters.AddWithValue("$id", Id(stats.Id));
        command.Parameters.AddWithValue("$matchId", Id(stats.MatchId));
        command.Parameters.AddWithValue("$side", (int)stats.Side);
        command.Parameters.AddWithValue("$possession", NullableValue(stats.PossessionPct));
        command.Parameters.AddWithValue("$shots", NullableValue(stats.Shots));
        command.Parameters.AddWithValue("$shotsOnTarget", NullableValue(stats.ShotsOnTarget));
        command.Parameters.AddWithValue("$corners", NullableValue(stats.Corners));
        command.Parameters.AddWithValue("$fouls", NullableValue(stats.Fouls));
        command.Parameters.AddWithValue("$passesCompleted", NullableValue(stats.PassesCompleted));
        command.Parameters.AddWithValue("$passesAttempted", NullableValue(stats.PassesAttempted));
        command.Parameters.AddWithValue("$duelsWon", NullableValue(stats.DuelsWon));
        command.Parameters.AddWithValue("$updatedAt", Date(stats.UpdatedAt));
        command.ExecuteNonQuery();
    }

    private static void AddMatchParameters(SqliteCommand command, Match match)
    {
        command.Parameters.AddWithValue("$id", Id(match.Id));
        command.Parameters.AddWithValue("$competitionId", Id(match.CompetitionId));
        command.Parameters.AddWithValue("$season", match.Season);
        command.Parameters.AddWithValue("$round", match.Round);
        command.Parameters.AddWithValue("$homeClubId", Id(match.HomeClubId));
        command.Parameters.AddWithValue("$awayClubId", Id(match.AwayClubId));
        command.Parameters.AddWithValue("$homeTeamName", match.HomeTeamName);
        command.Parameters.AddWithValue("$awayTeamName", match.AwayTeamName);
        command.Parameters.AddWithValue("$kickoffAt", Date(match.KickoffAt));
        command.Parameters.AddWithValue("$stadium", match.Stadium);
        command.Parameters.AddWithValue("$status", (int)match.Status);
        command.Parameters.AddWithValue("$homeScore", NullableValue(match.HomeScore));
        command.Parameters.AddWithValue("$awayScore", NullableValue(match.AwayScore));
        command.Parameters.AddWithValue("$homeFormation", match.HomeFormation);
        command.Parameters.AddWithValue("$awayFormation", match.AwayFormation);
        command.Parameters.AddWithValue("$notes", match.Notes);
        command.Parameters.AddWithValue("$updatedAt", Date(match.UpdatedAt));
    }

    private static Match ReadMatch(SqliteDataReader reader) => new()
    {
        Id = ReadGuid(reader, 0),
        CompetitionId = ReadGuid(reader, 1),
        Season = reader.GetString(2),
        Round = reader.GetString(3),
        HomeClubId = ReadGuid(reader, 4),
        AwayClubId = ReadGuid(reader, 5),
        HomeTeamName = reader.GetString(6),
        AwayTeamName = reader.GetString(7),
        KickoffAt = ReadDate(reader, 8),
        Stadium = reader.GetString(9),
        Status = ReadEnum<MatchStatus>(reader, 10),
        HomeScore = ReadNullableInt(reader, 11),
        AwayScore = ReadNullableInt(reader, 12),
        HomeFormation = reader.GetString(13),
        AwayFormation = reader.GetString(14),
        Notes = reader.GetString(15),
        CreatedAt = ReadDate(reader, 16),
        UpdatedAt = ReadDate(reader, 17)
    };
}
