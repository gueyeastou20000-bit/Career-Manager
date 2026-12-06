using Carreer_manager.Services.AI.Admin.Models;

namespace Carreer_manager.Services.AI.Admin.Contracts;

/// <summary>
/// Service de détection d'anomalies sur un jeu de données autorisé.
/// Distingue anomalie confirmée, suspicion et information insuffisante.
/// </summary>
public interface IAnomalyDetectionService
{
    Task<AdminAnalysisResult> DetectAsync(
        IReadOnlyList<AdminAuditRecord> records,
        CancellationToken cancellationToken = default);
}
