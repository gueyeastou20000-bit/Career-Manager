using System.Globalization;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

public sealed class SqlitePlayerMediaRepository : IPlayerMediaRepository
{
    private readonly DatabaseConnectionFactory _factory;

    public SqlitePlayerMediaRepository(DatabaseConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    public IReadOnlyList<PlayerMedia> GetByPlayerId(Guid playerId)
    {
        ValidateId(playerId, nameof(playerId));
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, PlayerId, FilePath, MediaType, Description, AddedAt
            FROM PlayerMedia WHERE PlayerId=$player AND Status=1
            ORDER BY AddedAt DESC, Id;
            """;
        command.Parameters.AddWithValue("$player", playerId.ToString("D"));
        using var reader = command.ExecuteReader();
        var items = new List<PlayerMedia>();
        while (reader.Read()) items.Add(Map(reader));
        return items;
    }

    public PlayerMedia? GetById(Guid mediaId)
    {
        ValidateId(mediaId, nameof(mediaId));
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT Id, PlayerId, FilePath, MediaType, Description, AddedAt
            FROM PlayerMedia WHERE Id=$id LIMIT 1;
            """;
        command.Parameters.AddWithValue("$id", mediaId.ToString("D"));
        using var reader = command.ExecuteReader();
        return reader.Read() ? Map(reader) : null;
    }

    public void Add(PlayerMedia media)
    {
        ArgumentNullException.ThrowIfNull(media);
        ValidateId(media.Id, nameof(media.Id));
        ValidateId(media.PlayerId, nameof(media.PlayerId));
        if (string.IsNullOrWhiteSpace(media.FilePath))
            throw new ArgumentException("Le chemin du média est obligatoire.", nameof(media));
        if (!Enum.IsDefined(typeof(PlayerMediaType), media.MediaType))
            throw new ArgumentOutOfRangeException(nameof(media.MediaType));
        if (media.Description?.Length > 500)
            throw new ArgumentOutOfRangeException(nameof(media.Description));

        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO PlayerMedia(Id, PlayerId, FilePath, MediaType, Description, AddedAt)
            VALUES($id, $player, $path, $type, $description, $added);
            """;
        command.Parameters.AddWithValue("$id", media.Id.ToString("D"));
        command.Parameters.AddWithValue("$player", media.PlayerId.ToString("D"));
        command.Parameters.AddWithValue("$path", media.FilePath);
        command.Parameters.AddWithValue("$type", (int)media.MediaType);
        command.Parameters.AddWithValue("$description", (object?)media.Description ?? DBNull.Value);
        command.Parameters.AddWithValue("$added", media.AddedAt.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }

    public bool Remove(Guid mediaId)
    {
        ValidateId(mediaId, nameof(mediaId));
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM PlayerMedia WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", mediaId.ToString("D"));
        return command.ExecuteNonQuery() == 1;
    }

    private static PlayerMedia Map(SqliteDataReader reader)
    {
        int typeValue = reader.GetInt32(3);
        if (!Enum.IsDefined(typeof(PlayerMediaType), typeValue))
            throw new InvalidDataException("Type de média joueur invalide en base.");
        return new PlayerMedia
        {
            Id = Guid.Parse(reader.GetString(0)),
            PlayerId = Guid.Parse(reader.GetString(1)),
            FilePath = reader.GetString(2),
            MediaType = (PlayerMediaType)typeValue,
            Description = reader.IsDBNull(4) ? null : reader.GetString(4),
            AddedAt = DateTimeOffset.Parse(reader.GetString(5), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind)
        };
    }

    private static void ValidateId(Guid id, string parameterName)
    {
        if (id == Guid.Empty) throw new ArgumentException("Identifiant vide.", parameterName);
    }
}
