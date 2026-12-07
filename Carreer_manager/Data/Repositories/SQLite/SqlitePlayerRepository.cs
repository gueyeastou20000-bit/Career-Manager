
using System.Globalization;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite de l'accès aux profils des joueurs.
/// </summary>
public sealed class SqlitePlayerRepository : IPlayerRepository
{
    public const int MaxSearchLimit = 50;
    public const int MaxSearchOffset = 1000;

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqlitePlayerRepository(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public Player? GetById(Guid id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, ClubId, FullName, BirthDate, PrimaryPosition,
                   StrongFoot, CurrentClub, PhotoPath, PhotoUpdatedAt, Status
            FROM Players
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue("$id", id.ToString("D"));

        using var reader = command.ExecuteReader();

        return reader.Read() ? ReadPlayer(reader) : null;
    }

    public IReadOnlyList<Player> GetAll(SqliteTransaction? transaction = null)
    {
        var players = new List<Player>();

        using var scope = SqliteConnectionScope.Open(_connectionFactory, transaction);
        using var command = scope.CreateCommand();

        command.CommandText = """
            SELECT Id, ClubId, FullName, BirthDate, PrimaryPosition,
                   StrongFoot, CurrentClub, PhotoPath, PhotoUpdatedAt, Status
            FROM Players
            ORDER BY FullName COLLATE NOCASE;
            """;

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            players.Add(ReadPlayer(reader));
        }

        return players;
    }

    /// <summary>
    /// Recherche en lecture seule. Les filtres null sont ignorés ; les critères
    /// fournis sont combinés avec AND. Les caractères LIKE saisis sont littéraux.
    /// SQLite LIKE par défaut ne garantit l'insensibilité à la casse que pour ASCII.
    /// </summary>
    public IReadOnlyList<Player> Search(
        string? name = null,
        Guid? clubId = null,
        ValidationStatus? status = null)
        => ExecuteSearch(name, clubId, status, limit: null);

    /// <summary>
    /// Recherche bornée en lecture seule avec clause SQL LIMIT/OFFSET obligatoire.
    /// </summary>
    public IReadOnlyList<Player> SearchBounded(
        string? name = null,
        Guid? clubId = null,
        ValidationStatus? status = null,
        int limit = 25,
        string? primaryPosition = null,
        int offset = 0)
    {
        if (limit <= 0 || limit > MaxSearchLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                limit,
                $"La limite de recherche doit être comprise entre 1 et {MaxSearchLimit}.");
        }

        if (offset < 0 || offset > MaxSearchOffset)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset),
                offset,
                $"Le décalage de pagination doit être compris entre 0 et {MaxSearchOffset}.");
        }

        return ExecuteSearch(name, clubId, status, limit, primaryPosition, offset);
    }

    private IReadOnlyList<Player> ExecuteSearch(
        string? name,
        Guid? clubId,
        ValidationStatus? status,
        int? limit,
        string? primaryPosition = null,
        int offset = 0)
    {
        if (clubId == Guid.Empty)
            throw new ArgumentException("L'identifiant du club est invalide.", nameof(clubId));

        if (status.HasValue && !Enum.IsDefined(typeof(ValidationStatus), status.Value))
            throw new ArgumentOutOfRangeException(nameof(status));

        var conditions = new List<string>();
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        if (!string.IsNullOrWhiteSpace(name))
        {
            string escapedName = name.Trim()
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal);
            conditions.Add("FullName LIKE $name ESCAPE '\\'");
            command.Parameters.AddWithValue("$name", $"%{escapedName}%");
        }

        if (clubId.HasValue)
        {
            conditions.Add("ClubId = $clubId");
            command.Parameters.AddWithValue("$clubId", clubId.Value.ToString("D"));
        }

        if (status.HasValue)
        {
            conditions.Add("Status = $status");
            command.Parameters.AddWithValue("$status", (int)status.Value);
        }

        if (!string.IsNullOrWhiteSpace(primaryPosition))
        {
            conditions.Add("PrimaryPosition = $primaryPosition COLLATE NOCASE");
            command.Parameters.AddWithValue("$primaryPosition", primaryPosition.Trim());
        }

        string whereClause = conditions.Count == 0
            ? string.Empty
            : $"WHERE {string.Join(" AND ", conditions)}";

        string limitClause = limit.HasValue ? "\nLIMIT $limit OFFSET $offset" : string.Empty;
        if (limit.HasValue)
        {
            command.Parameters.AddWithValue("$limit", limit.Value);
            command.Parameters.AddWithValue("$offset", offset);
        }

        command.CommandText = $"""
            SELECT Id, ClubId, FullName, BirthDate, PrimaryPosition,
                   StrongFoot, CurrentClub, PhotoPath, PhotoUpdatedAt, Status
            FROM Players
            {whereClause}
            ORDER BY FullName COLLATE NOCASE, Id{limitClause};
            """;

        var players = new List<Player>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            players.Add(ReadPlayer(reader));

        return players;
    }

    public IReadOnlyList<Player> GetByClubId(Guid clubId)
    {
        var players = new List<Player>();

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, ClubId, FullName, BirthDate, PrimaryPosition,
                   StrongFoot, CurrentClub, PhotoPath, PhotoUpdatedAt, Status
            FROM Players
            WHERE ClubId = $clubId
            ORDER BY FullName COLLATE NOCASE;
            """;

        command.Parameters.AddWithValue("$clubId", clubId.ToString("D"));

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            players.Add(ReadPlayer(reader));
        }

        return players;
    }

    public void Add(Player player, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(player);
        ValidatePlayer(player);

        using var scope = SqliteConnectionScope.Open(_connectionFactory, transaction);
        using var command = scope.CreateCommand();

        command.CommandText = """
            INSERT INTO Players (
                Id, ClubId, FullName, BirthDate, PrimaryPosition,
                StrongFoot, CurrentClub, PhotoPath, PhotoUpdatedAt, Status
            )
            VALUES (
                $id, $clubId, $fullName, $birthDate, $primaryPosition,
                $strongFoot, $currentClub, $photoPath, $photoUpdatedAt, $status
            );
            """;

        AddPlayerParameters(command, player);

        command.ExecuteNonQuery();
    }

    public void Update(Player player)
    {
        ArgumentNullException.ThrowIfNull(player);
        ValidatePlayer(player);

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            UPDATE Players
            SET ClubId = $clubId,
                FullName = $fullName,
                BirthDate = $birthDate,
                PrimaryPosition = $primaryPosition,
                StrongFoot = $strongFoot,
                CurrentClub = $currentClub,
                PhotoPath = $photoPath,
                PhotoUpdatedAt = $photoUpdatedAt,
                Status = $status
            WHERE Id = $id;
            """;

        AddPlayerParameters(command, player);

        int affectedRows = command.ExecuteNonQuery();

        if (affectedRows == 0)
        {
            throw new KeyNotFoundException(
                $"Aucun joueur trouvé avec l'identifiant {player.Id}.");
        }
    }

    public void UpdateStatus(Guid playerId, ValidationStatus status)
    {
        if (playerId == Guid.Empty)
            throw new ArgumentException("L'identifiant du joueur est invalide.", nameof(playerId));

        if (!Enum.IsDefined(typeof(ValidationStatus), status))
            throw new ArgumentOutOfRangeException(nameof(status));

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            UPDATE Players
            SET Status = $status
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue("$id", playerId.ToString("D"));
        command.Parameters.AddWithValue("$status", (int)status);

        int affectedRows = command.ExecuteNonQuery();

        if (affectedRows == 0)
        {
            throw new KeyNotFoundException(
                $"Aucun joueur trouvé avec l'identifiant {playerId}.");
        }
    }

    private static Player ReadPlayer(SqliteDataReader reader)
    {
        var status = (ValidationStatus)reader.GetInt32(9);

        if (!Enum.IsDefined(typeof(ValidationStatus), status))
        {
            throw new InvalidOperationException(
                $"Statut de validation inconnu dans la base : {(int)status}.");
        }

        return new Player
        {
            Id = Guid.Parse(reader.GetString(0)),
            ClubId = reader.IsDBNull(1)
                ? null
                : Guid.Parse(reader.GetString(1)),
            FullName = reader.GetString(2),
            BirthDate = DateOnly.ParseExact(
                reader.GetString(3),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture),
            PrimaryPosition = reader.GetString(4),
            StrongFoot = reader.GetString(5),
            CurrentClub = reader.GetString(6),
            PhotoPath = reader.IsDBNull(7) ? null : reader.GetString(7),
            PhotoUpdatedAt = reader.IsDBNull(8)
                ? null
                : DateTimeOffset.Parse(
                    reader.GetString(8),
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind),
            Status = status
        };
    }

    private static void AddPlayerParameters(
        SqliteCommand command,
        Player player)
    {
        command.Parameters.AddWithValue("$id", player.Id.ToString("D"));

        command.Parameters.AddWithValue(
            "$clubId",
            player.ClubId.HasValue
                ? player.ClubId.Value.ToString("D")
                : DBNull.Value);

        command.Parameters.AddWithValue("$fullName", player.FullName);

        // The existing NOT NULL column stores the unknown-date sentinel as 0001-01-01.
        command.Parameters.AddWithValue(
            "$birthDate",
            player.BirthDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));

        command.Parameters.AddWithValue("$primaryPosition", player.PrimaryPosition);
        command.Parameters.AddWithValue("$strongFoot", player.StrongFoot);
        command.Parameters.AddWithValue("$currentClub", player.CurrentClub);

        command.Parameters.AddWithValue(
            "$photoPath",
            player.PhotoPath is null ? DBNull.Value : player.PhotoPath);

        command.Parameters.AddWithValue(
            "$photoUpdatedAt",
            player.PhotoUpdatedAt.HasValue
                ? player.PhotoUpdatedAt.Value.ToString("O", CultureInfo.InvariantCulture)
                : DBNull.Value);

        command.Parameters.AddWithValue("$status", (int)player.Status);
    }

    private static void ValidatePlayer(Player player)
    {
        if (player.Id == Guid.Empty)
            throw new ArgumentException("L'identifiant du joueur est invalide.");

        if (string.IsNullOrWhiteSpace(player.FullName))
            throw new ArgumentException("Le nom du joueur est obligatoire.");

        if (string.IsNullOrWhiteSpace(player.PrimaryPosition))
            throw new ArgumentException("La position du joueur est obligatoire.");

        if (!Enum.IsDefined(typeof(ValidationStatus), player.Status))
            throw new ArgumentOutOfRangeException(nameof(player.Status));
    }
}
