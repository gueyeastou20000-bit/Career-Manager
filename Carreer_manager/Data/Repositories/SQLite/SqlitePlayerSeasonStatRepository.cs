using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using static Carreer_manager.Data.Repositories.SQLite.MatchSqliteValues;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite des statistiques agrégées par saison.
/// </summary>
public sealed class SqlitePlayerSeasonStatRepository : IPlayerSeasonStatRepository
{
    public const int MaxStatLimit = 25;

    private const string Columns = """
        Id, PlayerId, Season, Competition, MatchesPlayed, MinutesPlayed, Goals, Assists,
        ProgressivePasses, PassCompletionRate, ExpectedGoals, DistanceKm, UpdatedAt
        """;

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqlitePlayerSeasonStatRepository(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public IReadOnlyList<PlayerSeasonStat> GetByPlayerId(Guid playerId)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns} FROM PlayerSeasonStats
            WHERE PlayerId = $playerId ORDER BY Season DESC, Competition;
            """;
        command.Parameters.AddWithValue("$playerId", Id(playerId));
        return ReadAll(command);
    }

    public IReadOnlyList<PlayerSeasonStat> GetByPlayerIdBounded(Guid playerId, int limit = 10)
    {
        RequireId(playerId, "du joueur");
        if (limit <= 0 || limit > MaxStatLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                limit,
                $"La limite de lecture des statistiques doit être comprise entre 1 et {MaxStatLimit}.");
        }

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns} FROM PlayerSeasonStats
            WHERE PlayerId = $playerId
            ORDER BY Season DESC, UpdatedAt DESC, Id
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$playerId", Id(playerId));
        command.Parameters.AddWithValue("$limit", limit);
        return ReadAll(command);
    }

    public PlayerSeasonStat? Get(Guid playerId, string season, string competition)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns} FROM PlayerSeasonStats
            WHERE PlayerId = $playerId AND Season = $season AND Competition = $competition;
            """;
        command.Parameters.AddWithValue("$playerId", Id(playerId));
        command.Parameters.AddWithValue("$season", season);
        command.Parameters.AddWithValue("$competition", competition);
        return ReadAll(command).FirstOrDefault();
    }

    public void Upsert(PlayerSeasonStat stat)
    {
        ArgumentNullException.ThrowIfNull(stat);
        RequireId(stat.Id, "de la statistique");
        RequireId(stat.PlayerId, "du joueur");
        if (string.IsNullOrWhiteSpace(stat.Season) || string.IsNullOrWhiteSpace(stat.Competition))
            throw new ArgumentException("La saison et la compétition sont obligatoires.");

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            INSERT INTO PlayerSeasonStats ({Columns})
            VALUES ($id, $playerId, $season, $competition, $matches, $minutes, $goals,
                    $assists, $progressive, $passRate, $xg, $distance, $updatedAt)
            ON CONFLICT (PlayerId, Season, Competition) DO UPDATE SET
                MatchesPlayed = excluded.MatchesPlayed,
                MinutesPlayed = excluded.MinutesPlayed,
                Goals = excluded.Goals,
                Assists = excluded.Assists,
                ProgressivePasses = excluded.ProgressivePasses,
                PassCompletionRate = excluded.PassCompletionRate,
                ExpectedGoals = excluded.ExpectedGoals,
                DistanceKm = excluded.DistanceKm,
                UpdatedAt = excluded.UpdatedAt;
            """;
        command.Parameters.AddWithValue("$id", Id(stat.Id));
        command.Parameters.AddWithValue("$playerId", Id(stat.PlayerId));
        command.Parameters.AddWithValue("$season", stat.Season);
        command.Parameters.AddWithValue("$competition", stat.Competition);
        command.Parameters.AddWithValue("$matches", stat.MatchesPlayed);
        command.Parameters.AddWithValue("$minutes", stat.MinutesPlayed);
        command.Parameters.AddWithValue("$goals", stat.Goals);
        command.Parameters.AddWithValue("$assists", stat.Assists);
        command.Parameters.AddWithValue("$progressive", stat.ProgressivePasses);
        command.Parameters.AddWithValue("$passRate", stat.PassCompletionRate);
        command.Parameters.AddWithValue("$xg", stat.ExpectedGoals);
        command.Parameters.AddWithValue("$distance", stat.DistanceKm);
        command.Parameters.AddWithValue("$updatedAt", Date(stat.UpdatedAt));
        command.ExecuteNonQuery();
    }

    private static List<PlayerSeasonStat> ReadAll(SqliteCommand command)
    {
        var list = new List<PlayerSeasonStat>();
        using var r = command.ExecuteReader();
        while (r.Read())
        {
            list.Add(new PlayerSeasonStat
            {
                Id = ReadGuid(r, 0),
                PlayerId = ReadGuid(r, 1),
                Season = r.GetString(2),
                Competition = r.GetString(3),
                MatchesPlayed = r.GetInt32(4),
                MinutesPlayed = r.GetInt32(5),
                Goals = r.GetInt32(6),
                Assists = r.GetInt32(7),
                ProgressivePasses = r.GetInt32(8),
                PassCompletionRate = r.GetDouble(9),
                ExpectedGoals = r.GetDouble(10),
                DistanceKm = r.GetDouble(11),
                UpdatedAt = ReadDate(r, 12)
            });
        }
        return list;
    }
}
