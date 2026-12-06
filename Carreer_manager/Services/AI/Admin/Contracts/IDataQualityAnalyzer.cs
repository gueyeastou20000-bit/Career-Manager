using Carreer_manager.Services.AI.Admin.Models;

namespace Carreer_manager.Services.AI.Admin.Contracts;

/// <summary>
/// Analyse de qualité des données autorisées (valeurs manquantes, doublons potentiels,
/// incohérences, relations suspectes, valeurs hors limites, données incomplètes).
/// </summary>
public interface IDataQualityAnalyzer
{
    Task<AdminAnalysisResult> AnalyzeAsync(
        IReadOnlyList<AdminAuditRecord> records,
        CancellationToken cancellationToken = default);
}
