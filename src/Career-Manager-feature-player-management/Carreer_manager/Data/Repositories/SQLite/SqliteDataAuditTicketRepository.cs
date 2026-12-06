
using System.Globalization;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite de la gestion des tickets d'audit.
/// Les tickets sont conservés pour préserver l'historique des anomalies.
/// </summary>
public sealed class SqliteDataAuditTicketRepository : IDataAuditTicketRepository
{
    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqliteDataAuditTicketRepository(
        DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public DataAuditTicket? GetById(Guid id)
    {
        if (id == Guid.Empty)
            throw new ArgumentException(
                "L'identifiant du ticket est invalide.",
                nameof(id));

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, AssignedAdminId, TargetEntity, TargetId,
                   AnomalyDescription, Status, CreatedAt
            FROM DataAuditTickets
            WHERE Id = $id;
            """;

        command.Parameters.AddWithValue("$id", id.ToString("D"));

        using var reader = command.ExecuteReader();

        return reader.Read() ? ReadTicket(reader) : null;
    }

    public IReadOnlyList<DataAuditTicket> GetByStatus(TicketStatus status)
    {
        ValidateStatus(status);

        var tickets = new List<DataAuditTicket>();

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT Id, AssignedAdminId, TargetEntity, TargetId,
                   AnomalyDescription, Status, CreatedAt
            FROM DataAuditTickets
            WHERE Status = $status
            ORDER BY CreatedAt DESC, Id;
            """;

        command.Parameters.AddWithValue("$status", (int)status);

        using var reader = command.ExecuteReader();

        while (reader.Read())
        {
            tickets.Add(ReadTicket(reader));
        }

        return tickets;
    }

    public void Add(DataAuditTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ValidateTicket(ticket);

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            INSERT INTO DataAuditTickets (
                Id, AssignedAdminId, TargetEntity, TargetId,
                AnomalyDescription, Status, CreatedAt
            )
            VALUES (
                $id, $assignedAdminId, $targetEntity, $targetId,
                $anomalyDescription, $status, $createdAt
            );
            """;

        AddTicketParameters(command, ticket);

        command.ExecuteNonQuery();
    }

    public void Update(DataAuditTicket ticket)
    {
        ArgumentNullException.ThrowIfNull(ticket);
        ValidateTicket(ticket);

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();

        command.CommandText = """
            UPDATE DataAuditTickets
            SET AssignedAdminId = $assignedAdminId,
                TargetEntity = $targetEntity,
                TargetId = $targetId,
                AnomalyDescription = $anomalyDescription,
                Status = $status
            WHERE Id = $id;
            """;

        AddTicketParameters(command, ticket);

        int affectedRows = command.ExecuteNonQuery();

        if (affectedRows == 0)
        {
            throw new KeyNotFoundException(
                $"Aucun ticket d'audit trouvé avec l'identifiant {ticket.Id}.");
        }
    }

    private static DataAuditTicket ReadTicket(SqliteDataReader reader)
    {
        var status = (TicketStatus)reader.GetInt32(5);

        if (!Enum.IsDefined(typeof(TicketStatus), status))
        {
            throw new InvalidOperationException(
                $"Statut de ticket inconnu dans la base : {(int)status}.");
        }

        return new DataAuditTicket
        {
            Id = Guid.Parse(reader.GetString(0)),
            AssignedAdminId = reader.IsDBNull(1)
                ? null
                : Guid.Parse(reader.GetString(1)),
            TargetEntity = reader.GetString(2),
            TargetId = Guid.Parse(reader.GetString(3)),
            AnomalyDescription = reader.GetString(4),
            Status = status,
            CreatedAt = DateTimeOffset.Parse(
                reader.GetString(6),
                CultureInfo.InvariantCulture,
                DateTimeStyles.RoundtripKind)
        };
    }

    private static void AddTicketParameters(
        SqliteCommand command,
        DataAuditTicket ticket)
    {
        command.Parameters.AddWithValue("$id", ticket.Id.ToString("D"));

        command.Parameters.AddWithValue(
            "$assignedAdminId",
            ticket.AssignedAdminId.HasValue
                ? ticket.AssignedAdminId.Value.ToString("D")
                : DBNull.Value);

        command.Parameters.AddWithValue("$targetEntity", ticket.TargetEntity);
        command.Parameters.AddWithValue("$targetId", ticket.TargetId.ToString("D"));
        command.Parameters.AddWithValue("$anomalyDescription", ticket.AnomalyDescription);
        command.Parameters.AddWithValue("$status", (int)ticket.Status);

        command.Parameters.AddWithValue(
            "$createdAt",
            ticket.CreatedAt.ToString("O", CultureInfo.InvariantCulture));
    }

    private static void ValidateTicket(DataAuditTicket ticket)
    {
        if (ticket.Id == Guid.Empty)
            throw new ArgumentException("L'identifiant du ticket est invalide.");

        if (ticket.TargetId == Guid.Empty)
            throw new ArgumentException("L'identifiant de l'entité cible est obligatoire.");

        if (string.IsNullOrWhiteSpace(ticket.TargetEntity))
            throw new ArgumentException("Le type de l'entité cible est obligatoire.");

        if (string.IsNullOrWhiteSpace(ticket.AnomalyDescription))
            throw new ArgumentException("La description de l'anomalie est obligatoire.");

        ValidateStatus(ticket.Status);
    }

    private static void ValidateStatus(TicketStatus status)
    {
        if (!Enum.IsDefined(typeof(TicketStatus), status))
        {
            throw new ArgumentOutOfRangeException(
                nameof(status),
                status,
                "Le statut du ticket est invalide.");
        }
    }
}
