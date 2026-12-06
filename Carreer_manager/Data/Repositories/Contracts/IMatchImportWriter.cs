using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

/// <summary>
/// Écriture atomique d'un import : tout est enregistré, ou rien en cas d'erreur.
/// Les données doivent avoir été validées au préalable (service d'import).
/// </summary>
public interface IMatchImportWriter
{
    void Write(IReadOnlyList<MatchImportBatch> batches);
}
