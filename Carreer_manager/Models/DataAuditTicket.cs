using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Models;

public sealed class DataAuditTicket
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? AssignedAdminId { get; set; }
    public string TargetEntity { get; set; } = string.Empty;
    public Guid TargetId { get; set; }
    public string AnomalyDescription { get; set; } = string.Empty;
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
