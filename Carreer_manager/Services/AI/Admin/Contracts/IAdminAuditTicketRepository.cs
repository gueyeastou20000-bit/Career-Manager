using Carreer_manager.Services.AI.Admin.Models;

namespace Carreer_manager.Services.AI.Admin.Contracts;

/// <summary>
/// Contrat de persistance des tickets d'audit IA administratifs avec recherche paginée
/// et conservation de l'historique des décisions.
/// </summary>
public interface IAdminAuditTicketRepository
{
    Task<AdminAuditTicket> CreateAsync(
        AdminAuditTicket ticket,
        CancellationToken cancellationToken = default);

    Task<AdminAuditTicket?> GetByIdAsync(
        Guid ticketId,
        CancellationToken cancellationToken = default);

    Task<AdminTicketPage> SearchAsync(
        AdminTicketQuery query,
        CancellationToken cancellationToken = default);

    Task<bool> TryTransitionStatusAsync(
        Guid ticketId,
        AdminAuditTicketStatus newStatus,
        AdminTicketDecisionRecord decisionRecord,
        CancellationToken cancellationToken = default);
}
