using Carreer_manager.Services.AI.Admin.Models;

namespace Carreer_manager.Services.AI.Admin.Contracts;

/// <summary>
/// Responsable du processus de validation humaine des propositions de correction.
/// Une approbation ne déclenche jamais l'exécution automatique de la correction.
/// </summary>
public interface IAdminActionValidator
{
    Task<AdminValidationResult> ValidateDecisionAsync(
        AdminValidationDecisionRequest? request,
        CancellationToken cancellationToken = default);
}
