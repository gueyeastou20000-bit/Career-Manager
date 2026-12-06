using Carreer_manager.Services.AI.Admin.Models;
using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Admin.Contracts;

/// <summary>
/// Accès contrôlé et borné aux données nécessaires aux audits administratifs.
/// Ne suppose aucune structure interne des entités M3/M4.
/// </summary>
public interface IAdminAuditDataProvider
{
    Task<AdminDataAccessResult> GetAuthorizedRecordsAsync(
        AdminAuditRequest request,
        UserIdentity trustedIdentity,
        CancellationToken cancellationToken = default);
}
