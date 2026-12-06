using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using static Carreer_manager.Data.Repositories.SQLite.MatchSqliteValues;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite du fil chronologique des matchs.
/// </summary>
public sealed class SqliteMatchEventRepository : IMatchEventRepository
{
    private const string Columns = """
        Id, MatchId, Type, Side, PlayerId, RelatedPlayerId, Minute, AddedTime,
        Sequence, PitchX, PitchY, Description, CreatedAt
        """;

    private const string ChronologicalOrder = "ORDER BY Minute, AddedTime, Sequence";

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqliteMatchEventRepository(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public MatchEvent? GetById(Guid id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM MatchEvents WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", Id(id));
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadEvent(reader) : null;
    }

    public IReadOnlyList<MatchEvent> GetByMatchId(Guid matchId)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM MatchEvents WHERE MatchId = $matchId {ChronologicalOrder};";
        command.Parameters.AddWithValue("$matchId", Id(matchId));
        return ReadAll(command);
    }

    public IReadOnlyList<MatchEvent> GetByPlayerId(Guid playerId)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT {Columns} FROM MatchEvents
            WHERE PlayerId = $playerId OR RelatedPlayerId = $playerId
            ORDER BY MatchId, Minute, AddedTime, Sequence;
            """;
        command.Parameters.AddWithValue("$playerId", Id(playerId));
        return ReadAll(command);
    }

    public void Add(MatchEvent matchEvent)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        Insert(connection, null, matchEvent);
    }

    public void Update(MatchEvent matchEvent)
    {
        ArgumentNullException.ThrowIfNull(matchEvent);
        RequireId(matchEvent.Id, "de l'événement");

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE MatchEvents
            SET Type = $type, Side = $side, PlayerId = $playerId,
                RelatedPlayerId = $relatedPlayerId, Minute = $minute,
                AddedTime = $addedTime, PitchX = $pitchX, PitchY = $pitchY,
                Description = $description
            WHERE Id = $id AND MatchId = $matchId;
            """;
        AddParameters(command, matchEvent);

        if (command.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException($"Aucun événement trouvé avec l'identifiant {matchEvent.Id}.");
    }

    public bool Delete(Guid id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM MatchEvents WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", Id(id));
        return command.ExecuteNonQuery() > 0;
    }

    internal static void Insert(SqliteConnection connection, SqliteTransaction? transaction, MatchEvent matchEvent)
    {
        ArgumentNullException.ThrowIfNull(matchEvent);
        RequireId(matchEvent.Id, "de l'événement");
        RequireId(matchEvent.MatchId, "du match");

        using var command = connection.CreateCommand();
        command.Transaction = transaction;

        // La séquence est calculée dans la même instruction pour garantir l'unicité.
        command.CommandText = $"""
            INSERT INTO MatchEvents ({Columns})
            SELECT $id, $matchId, $type, $side, $playerId, $relatedPlayerId, $minute,
                   $addedTime,
                   CASE WHEN $sequence > 0 THEN $sequence
                        ELSE COALESCE(MAX(Sequence), 0) + 1 END,
                   $pitchX, $pitchY, $description, $createdAt
            FROM MatchEvents WHERE MatchId = $matchId;

            SELECT Sequence FROM MatchEvents WHERE Id = $id;
            """;
        AddParameters(command, matchEvent);
        command.Parameters.AddWithValue("$sequence", matchEvent.Sequence);
        command.Parameters.AddWithValue("$createdAt", Date(matchEvent.CreatedAt));

        matchEvent.Sequence = Convert.ToInt32(command.ExecuteScalar());
    }

    private static void AddParameters(SqliteCommand command, MatchEvent matchEvent)
    {
        command.Parameters.AddWithValue("$id", Id(matchEvent.Id));
        command.Parameters.AddWithValue("$matchId", Id(matchEvent.MatchId));
        command.Parameters.AddWithValue("$type", (int)matchEvent.Type);
        command.Parameters.AddWithValue("$side", EnumValue(matchEvent.Side));
        command.Parameters.AddWithValue("$playerId", Id(matchEvent.PlayerId));
        command.Parameters.AddWithValue("$relatedPlayerId", Id(matchEvent.RelatedPlayerId));
        command.Parameters.AddWithValue("$minute", matchEvent.Minute);
        command.Parameters.AddWithValue("$addedTime", matchEvent.AddedTime);
        command.Parameters.AddWithValue("$pitchX", NullableValue(matchEvent.PitchX));
        command.Parameters.AddWithValue("$pitchY", NullableValue(matchEvent.PitchY));
        command.Parameters.AddWithValue("$description", matchEvent.Description);
    }

    private static List<MatchEvent> ReadAll(SqliteCommand command)
    {
        var events = new List<MatchEvent>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            events.Add(ReadEvent(reader));
        return events;
    }

    private static MatchEvent ReadEvent(SqliteDataReader reader) => new()
    {
        Id = ReadGuid(reader, 0),
        MatchId = ReadGuid(reader, 1),
        Type = ReadEnum<MatchEventType>(reader, 2),
        Side = ReadNullableEnum<TeamSide>(reader, 3),
        PlayerId = ReadNullableGuid(reader, 4),
        RelatedPlayerId = ReadNullableGuid(reader, 5),
        Minute = reader.GetInt32(6),
        AddedTime = reader.GetInt32(7),
        Sequence = reader.GetInt32(8),
        PitchX = ReadNullableDouble(reader, 9),
        PitchY = ReadNullableDouble(reader, 10),
        Description = reader.GetString(11),
        CreatedAt = ReadDate(reader, 12)
    };
}
