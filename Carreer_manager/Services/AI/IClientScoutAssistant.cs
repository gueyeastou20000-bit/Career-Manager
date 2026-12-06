namespace Carreer_manager.Services.AI;

/// <summary>
/// Contrat applicatif typé du module Scout AI.
/// Les résultats et preuves sont construits par l'application à partir des données autorisées.
/// </summary>
public interface IClientScoutAssistant
{
    Task<ScoutPlayerSearchResult> SearchPlayersAsync(
        ScoutPlayerSearchRequest? request,
        CancellationToken cancellationToken = default);

    Task<ScoutReportSummaryResult> SummarizeReportsAsync(
        ScoutReportSummaryRequest? request,
        CancellationToken cancellationToken = default);

    Task<ScoutPlayerComparisonResult> ComparePlayersAsync(
        ScoutPlayerComparisonRequest? request,
        CancellationToken cancellationToken = default);
}
