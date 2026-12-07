using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using static Carreer_manager.Data.Repositories.SQLite.MatchSqliteValues;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite des actions spatiales rattachées aux performances.
/// </summary>
public sealed class SqlitePitchEventRepository : IPitchEventRepository
{
    private const string Columns = """
        pe.Id, pe.MatchPerformanceId, pe.Type, pe.StartX, pe.StartY, pe.EndX, pe.EndY,
        pe.VideoTimestampSec, pe.Minute, pe.IsSuccessful, pe.ExpectedGoals
        """;

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqlitePitchEventRepository(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public IReadOnlyList<PitchEvent> GetByMatchPerformanceId(Guid matchPerformanceId)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns} FROM PitchEvents pe
            WHERE pe.MatchPerformanceId = $id
            ORDER BY COALESCE(pe.Minute, 0), pe.VideoTimestampSec, pe.Id;
            """;
        command.Parameters.AddWithValue("$id", Id(matchPerformanceId));
        return ReadAll(command);
    }

    public IReadOnlyList<PitchEvent> GetByMatchId(Guid matchId)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns} FROM PitchEvents pe
            INNER JOIN MatchPerformances mp ON mp.Id = pe.MatchPerformanceId
            WHERE mp.MatchId = $matchId
            ORDER BY COALESCE(pe.Minute, 0), pe.VideoTimestampSec, pe.Id;
            """;
        command.Parameters.AddWithValue("$matchId", Id(matchId));
        return ReadAll(command);
    }

    public void Add(PitchEvent pitchEvent)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        Insert(connection, null, pitchEvent);
    }

    public bool Delete(Guid id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM PitchEvents WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", Id(id));
        return command.ExecuteNonQuery() > 0;
    }

    internal static void Insert(SqliteConnection connection, SqliteTransaction? transaction, PitchEvent e)
    {
        ArgumentNullException.ThrowIfNull(e);
        RequireId(e.Id, "de l'action");
        RequireId(e.MatchPerformanceId, "de la performance");

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO PitchEvents (
                Id, MatchPerformanceId, Type, StartX, StartY, EndX, EndY,
                VideoTimestampSec, Minute, IsSuccessful, ExpectedGoals)
            VALUES ($id, $performanceId, $type, $startX, $startY, $endX, $endY,
                    $video, $minute, $success, $xg);
            """;
        command.Parameters.AddWithValue("$id", Id(e.Id));
        command.Parameters.AddWithValue("$performanceId", Id(e.MatchPerformanceId));
        command.Parameters.AddWithValue("$type", (int)e.Type);
        command.Parameters.AddWithValue("$startX", e.StartX);
        command.Parameters.AddWithValue("$startY", e.StartY);
        command.Parameters.AddWithValue("$endX", e.EndX);
        command.Parameters.AddWithValue("$endY", e.EndY);
        command.Parameters.AddWithValue("$video", e.VideoTimestampSec);
        command.Parameters.AddWithValue("$minute", NullableValue(e.Minute));
        command.Parameters.AddWithValue("$success",
            e.IsSuccessful.HasValue ? (e.IsSuccessful.Value ? 1 : 0) : DBNull.Value);
        command.Parameters.AddWithValue("$xg", NullableValue(e.ExpectedGoals));
        command.ExecuteNonQuery();
    }

    private static List<PitchEvent> ReadAll(SqliteCommand command)
    {
        var list = new List<PitchEvent>();
        using var r = command.ExecuteReader();
        while (r.Read())
        {
            list.Add(new PitchEvent
            {
                Id = ReadGuid(r, 0),
                MatchPerformanceId = ReadGuid(r, 1),
                Type = ReadEnum<EventType>(r, 2),
                StartX = r.GetDouble(3),
                StartY = r.GetDouble(4),
                EndX = r.GetDouble(5),
                EndY = r.GetDouble(6),
                VideoTimestampSec = r.GetInt32(7),
                Minute = ReadNullableInt(r, 8),
                IsSuccessful = ReadNullableBool(r, 9),
                ExpectedGoals = ReadNullableDouble(r, 10)
            });
        }
        return list;
    }
}
