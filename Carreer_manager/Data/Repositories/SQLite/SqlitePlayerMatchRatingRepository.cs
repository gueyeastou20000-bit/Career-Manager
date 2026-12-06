using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using static Carreer_manager.Data.Repositories.SQLite.MatchSqliteValues;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite des évaluations subjectives (en ajout seul).
/// </summary>
public sealed class SqlitePlayerMatchRatingRepository : IPlayerMatchRatingRepository
{
    private const string Columns = """
        Id, MatchId, PlayerId, AuthorId, AuthorRole, EvaluatedAt, Technical, Tactical,
        Physical, Mental, Collective, Overall, OverallMethod, Comment, Observations,
        SupersedesRatingId
        """;

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqlitePlayerMatchRatingRepository(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public PlayerMatchRating? GetById(Guid id) =>
        Query("Id = $id", Id(id)).FirstOrDefault();

    public IReadOnlyList<PlayerMatchRating> GetByMatchId(Guid matchId) =>
        Query("MatchId = $id ORDER BY EvaluatedAt, Id", Id(matchId));

    public IReadOnlyList<PlayerMatchRating> GetByPlayerId(Guid playerId) =>
        Query("PlayerId = $id ORDER BY EvaluatedAt, Id", Id(playerId));

    public void Add(PlayerMatchRating rating)
    {
        ArgumentNullException.ThrowIfNull(rating);
        RequireId(rating.Id, "de l'évaluation");
        RequireId(rating.MatchId, "du match");
        RequireId(rating.PlayerId, "du joueur");
        RequireId(rating.AuthorId, "de l'auteur");

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            INSERT INTO PlayerMatchRatings ({Columns})
            VALUES ($id, $matchId, $playerId, $authorId, $authorRole, $evaluatedAt,
                    $technical, $tactical, $physical, $mental, $collective, $overall,
                    $method, $comment, $observations, $supersedes);
            """;
        command.Parameters.AddWithValue("$id", Id(rating.Id));
        command.Parameters.AddWithValue("$matchId", Id(rating.MatchId));
        command.Parameters.AddWithValue("$playerId", Id(rating.PlayerId));
        command.Parameters.AddWithValue("$authorId", Id(rating.AuthorId));
        command.Parameters.AddWithValue("$authorRole", (int)rating.AuthorRole);
        command.Parameters.AddWithValue("$evaluatedAt", Date(rating.EvaluatedAt));
        command.Parameters.AddWithValue("$technical", rating.Technical);
        command.Parameters.AddWithValue("$tactical", rating.Tactical);
        command.Parameters.AddWithValue("$physical", rating.Physical);
        command.Parameters.AddWithValue("$mental", rating.Mental);
        command.Parameters.AddWithValue("$collective", rating.Collective);
        command.Parameters.AddWithValue("$overall", rating.Overall);
        command.Parameters.AddWithValue("$method", (int)rating.OverallMethod);
        command.Parameters.AddWithValue("$comment", rating.Comment);
        command.Parameters.AddWithValue("$observations", rating.Observations);
        command.Parameters.AddWithValue("$supersedes", Id(rating.SupersedesRatingId));
        command.ExecuteNonQuery();
    }

    private List<PlayerMatchRating> Query(string whereAndOrder, string id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM PlayerMatchRatings WHERE {whereAndOrder};";
        command.Parameters.AddWithValue("$id", id);

        var list = new List<PlayerMatchRating>();
        using var r = command.ExecuteReader();
        while (r.Read())
        {
            list.Add(new PlayerMatchRating
            {
                Id = ReadGuid(r, 0),
                MatchId = ReadGuid(r, 1),
                PlayerId = ReadGuid(r, 2),
                AuthorId = ReadGuid(r, 3),
                AuthorRole = ReadEnum<UserRole>(r, 4),
                EvaluatedAt = ReadDate(r, 5),
                Technical = r.GetDouble(6),
                Tactical = r.GetDouble(7),
                Physical = r.GetDouble(8),
                Mental = r.GetDouble(9),
                Collective = r.GetDouble(10),
                Overall = r.GetDouble(11),
                OverallMethod = ReadEnum<RatingMethod>(r, 12),
                Comment = r.GetString(13),
                Observations = r.GetString(14),
                SupersedesRatingId = ReadNullableGuid(r, 15)
            });
        }
        return list;
    }
}
