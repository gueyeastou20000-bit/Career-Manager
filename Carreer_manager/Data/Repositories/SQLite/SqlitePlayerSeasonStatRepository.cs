using System.Globalization;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite de la lecture bornée des statistiques saisonnières.
/// </summary>
public sealed class SqlitePlayerSeasonStatRepository : IPlayerSeasonStatRepository
{
    public const int MaxStatLimit = 25;

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqlitePlayerSeasonStatRepository(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public IReadOnlyList<PlayerSeasonStat> GetByPlayerIdBounded(Guid playerId, int limit = 10)
    {
        if (playerId == Guid.Empty)
            throw new ArgumentException("L'identifiant du joueur est invalide.", nameof(playerId));

        if (limit <= 0 || limit > MaxStatLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                limit,
                $"La limite de lecture des statistiques doit être comprise entre 1 et {MaxStatLimit}.");
        }

        var stats = new List<PlayerSeasonStat>();

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, PlayerId, Season, Competition,
                   MatchesPlayed, MinutesPlayed, Goals, Assists,
                   ProgressivePasses, PassCompletionRate, ExpectedGoals,
                   DistanceKm, UpdatedAt
            FROM PlayerSeasonStats
            WHERE PlayerId = $playerId
            ORDER BY Season DESC, UpdatedAt DESC, Id
            LIMIT $limit;
            """;

        command.Parameters.AddWithValue("$playerId", playerId.ToString("D"));
        command.Parameters.AddWithValue("$limit", limit);

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            stats.Add(ReadStat(reader));
        }

        return stats;
    }

    private static PlayerSeasonStat ReadStat(SqliteDataReader reader)
    {
        return new PlayerSeasonStat
        {
            Id = Guid.Parse(reader.GetString(0)),
            PlayerId = Guid.Parse(reader.GetString(1)),
            Season = reader.GetString(2),
            Competition = reader.GetString(3),
            MatchesPlayed = reader.GetInt32(4),
            MinutesPlayed = reader.GetInt32(5),
            Goals = reader.GetInt32(6),
            Assists = reader.GetInt32(7),
            ProgressivePasses = reader.GetInt32(8),
            PassCompletionRate = reader.GetDouble(9),
            ExpectedGoals = reader.GetDouble(10),
            DistanceKm = reader.GetDouble(11),
            UpdatedAt = DateTimeOffset.Parse(
                reader.GetString(12),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind)
        };
    }
}
