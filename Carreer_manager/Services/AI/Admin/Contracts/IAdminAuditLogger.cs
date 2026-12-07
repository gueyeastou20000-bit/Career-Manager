using Carreer_manager.Services.AI.Admin.Models;

namespace Carreer_manager.Services.AI.Admin.Contracts;

/// <summary>
/// Journalisation sécurisée des opérations d'audit et décisions humaines.
/// </summary>
public interface IAdminAuditLogger
{
    Task LogAsync(
        AdminAuditLogEntry entry,
        CancellationToken cancellationToken = default);
}
