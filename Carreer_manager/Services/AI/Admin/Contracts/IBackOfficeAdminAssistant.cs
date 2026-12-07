using Carreer_manager.Services.AI.Admin.Models;

namespace Carreer_manager.Services.AI.Admin.Contracts;

/// <summary>
/// Point d'entrée principal de l'assistant administrateur BackOffice.
/// Vérifie le contexte et les autorisations, orchestre les analyses et propose
/// des actions sans jamais les exécuter automatiquement.
/// </summary>
public interface IBackOfficeAdminAssistant
{
    Task<AdminAuditResponse> RunAuditAsync(
        AdminAuditRequest? request,
        CancellationToken cancellationToken = default);
}
