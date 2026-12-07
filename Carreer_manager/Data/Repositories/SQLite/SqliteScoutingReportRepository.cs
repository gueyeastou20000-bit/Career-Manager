
using System.Globalization;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite de l'accès aux rapports de scouting.
/// Les rapports sont conservés comme historique d'évaluations.
/// </summary>
public sealed class SqliteScoutingReportRepository : IScoutingReportRepository
{
    public const int MaxReportLimit = 50;

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqliteScoutingReportRepository(
        DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public ScoutingReport? GetById(Guid id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException("L'identifiant du rapport est invalide.", nameof(id));

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, PlayerId, AuthorId, CreatedAt,
                   TechnicalRating, TacticalRating,
                   PhysicalRating, MentalRating, QualitativeNotes
            FROM ScoutingReports
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue("$id", id.ToString("D"));

        using var reader = command.ExecuteReader();

        return reader.Read() ? ReadReport(reader) : null;
    }

    public IReadOnlyList<ScoutingReport> GetByPlayerId(Guid playerId)
        => ReadReportsByPlayerId(playerId, limit: null);

    /// <summary>
    /// Lecture bornée des rapports d'un joueur avec clause SQL LIMIT obligatoire.
    /// </summary>
    public IReadOnlyList<ScoutingReport> GetByPlayerIdBounded(Guid playerId, int limit = 20)
    {
        if (limit <= 0 || limit > MaxReportLimit)
        {
            throw new ArgumentOutOfRangeException(
                nameof(limit),
                limit,
                $"La limite de lecture des rapports doit être comprise entre 1 et {MaxReportLimit}.");
        }

        return ReadReportsByPlayerId(playerId, limit);
    }

    private IReadOnlyList<ScoutingReport> ReadReportsByPlayerId(Guid playerId, int? limit)
    {
        if (playerId == Guid.Empty)
            throw new ArgumentException("L'identifiant du joueur est invalide.", nameof(playerId));

        var reports = new List<ScoutingReport>();

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        string limitClause = limit.HasValue ? "\nLIMIT $limit" : string.Empty;
        if (limit.HasValue)
            command.Parameters.AddWithValue("$limit", limit.Value);

        command.CommandText = $"""
            SELECT Id, PlayerId, AuthorId, CreatedAt,
                   TechnicalRating, TacticalRating,
                   PhysicalRating, MentalRating, QualitativeNotes
            FROM ScoutingReports
            WHERE PlayerId = $playerId
            ORDER BY CreatedAt DESC, Id{limitClause};
            """;

        command.Parameters.AddWithValue("$playerId", playerId.ToString("D"));

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            reports.Add(ReadReport(reader));
        }

        return reports;
    }

    public void Add(ScoutingReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        ValidateReport(report);

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO ScoutingReports (
                Id, PlayerId, AuthorId, CreatedAt,
                TechnicalRating, TacticalRating,
                PhysicalRating, MentalRating, QualitativeNotes
            )
            VALUES (
                $id, $playerId, $authorId, $createdAt,
                $technicalRating, $tacticalRating,
                $physicalRating, $mentalRating, $qualitativeNotes
            );
            """;

        command.Parameters.AddWithValue("$id", report.Id.ToString("D"));
        command.Parameters.AddWithValue("$playerId", report.PlayerId.ToString("D"));
        command.Parameters.AddWithValue("$authorId", report.AuthorId.ToString("D"));

        command.Parameters.AddWithValue(
            "$createdAt",
            report.CreatedAt.ToString("O", CultureInfo.InvariantCulture));

        command.Parameters.AddWithValue("$technicalRating", report.TechnicalRating);
        command.Parameters.AddWithValue("$tacticalRating", report.TacticalRating);
        command.Parameters.AddWithValue("$physicalRating", report.PhysicalRating);
        command.Parameters.AddWithValue("$mentalRating", report.MentalRating);
        command.Parameters.AddWithValue("$qualitativeNotes", report.QualitativeNotes);

        command.ExecuteNonQuery();
    }

    private static ScoutingReport ReadReport(SqliteDataReader reader)
    {
        return new ScoutingReport
        {
            Id = Guid.Parse(reader.GetString(0)),
            PlayerId = Guid.Parse(reader.GetString(1)),
            AuthorId = Guid.Parse(reader.GetString(2)),
            CreatedAt = DateTimeOffset.Parse(
                reader.GetString(3),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind),
            TechnicalRating = reader.GetInt32(4),
            TacticalRating = reader.GetInt32(5),
            PhysicalRating = reader.GetInt32(6),
            MentalRating = reader.GetInt32(7),
            QualitativeNotes = reader.GetString(8)
        };
    }


    private static void ValidateReport(ScoutingReport report)
    {
        if (report.Id == Guid.Empty)
            throw new ArgumentException("L'identifiant du rapport est invalide.");

        if (report.PlayerId == Guid.Empty)
            throw new ArgumentException("Le joueur associé au rapport est obligatoire.");

        if (report.AuthorId == Guid.Empty)
            throw new ArgumentException("L'auteur du rapport est obligatoire.");

        ValidateRating(report.TechnicalRating, nameof(report.TechnicalRating));
        ValidateRating(report.TacticalRating, nameof(report.TacticalRating));
        ValidateRating(report.PhysicalRating, nameof(report.PhysicalRating));
        ValidateRating(report.MentalRating, nameof(report.MentalRating));
    }

    private static void ValidateRating(int rating, string propertyName)
    {
        if (rating < 0 || rating > 10)
        {
            throw new ArgumentOutOfRangeException(
                propertyName,
                rating,
                "Une évaluation doit être comprise entre 0 et 10.");
        }
    }

}
