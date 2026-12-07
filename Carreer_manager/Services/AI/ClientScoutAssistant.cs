using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;
using Carreer_manager.Services.AI.Orchestration;

namespace Carreer_manager.Services.AI;

/// <summary>
/// Façonnage applicatif Scout AI au-dessus de <see cref="IAiOrchestrator"/>.
/// Ne fait jamais confiance à <see cref="AssistantContext.RequesterRole"/> et ne désérialise
/// jamais les réponses LLM en entités métier ou en preuves.
/// </summary>
public sealed class ClientScoutAssistant : IClientScoutAssistant, IAssistantService
{
    private const int MaximumQueryLength = 512;
    private const int MaximumNameFilterLength = 100;
    private const int MaximumPositionFilterLength = 64;
    private const int MaximumSearchLimit = 50;
    private const int MaximumReportLimit = 50;
    private const int MinimumComparisonPlayers = 2;
    private const int MaximumComparisonPlayers = 5;

    private readonly IAiOrchestrator _orchestrator;

    public ClientScoutAssistant(IAiOrchestrator orchestrator)
    {
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
    }

    public async Task<ScoutPlayerSearchResult> SearchPlayersAsync(
        ScoutPlayerSearchRequest? request,
        CancellationToken cancellationToken = default)
    {
        Guid? correlationId = NormalizeCorrelationId(request?.CorrelationId);
        if (request is null
            || request.CorrelationId == Guid.Empty
            || request.Limit <= 0
            || request.Limit > MaximumSearchLimit
            || (request.NaturalLanguagePrompt is not null && request.NaturalLanguagePrompt.Length > MaximumQueryLength)
            || !IsValidSearchCriteria(request.Criteria, out bool hasAnyCriterion))
        {
            return ScoutPlayerSearchResult.Failure(ScoutAiStatus.InvalidRequest, "invalid_request", correlationId);
        }

        bool hasNaturalPrompt = !string.IsNullOrWhiteSpace(request.NaturalLanguagePrompt);
        if (!hasAnyCriterion && !hasNaturalPrompt)
        {
            return ScoutPlayerSearchResult.Failure(ScoutAiStatus.InvalidRequest, "invalid_request", correlationId);
        }

        if (cancellationToken.IsCancellationRequested)
            return ScoutPlayerSearchResult.Failure(ScoutAiStatus.Cancelled, "cancelled", correlationId);

        AiPlayerSearchFilter? searchFilter = request.Criteria is null
            ? null
            : new AiPlayerSearchFilter(
                NameContains: string.IsNullOrWhiteSpace(request.Criteria.NameContains) ? null : request.Criteria.NameContains.Trim(),
                ClubId: request.Criteria.ClubId,
                PrimaryPosition: string.IsNullOrWhiteSpace(request.Criteria.PrimaryPosition) ? null : request.Criteria.PrimaryPosition.Trim(),
                Status: request.Criteria.Status);

        string prompt = hasNaturalPrompt
            ? request.NaturalLanguagePrompt!.Trim()
            : "Résumer les profils de joueurs correspondant aux critères autorisés.";

        var orchestrationRequest = new AiOrchestrationRequest(
            Operation: AiOrchestrationOperation.PlayerSearch,
            Resource: new AiResourceDescriptor(
                ClubId: request.Criteria?.ClubId,
                ResourceType: "Player"),
            ResourceIds: null,
            Prompt: prompt,
            CorrelationId: correlationId,
            MaxItems: request.Limit,
            SearchFilter: searchFilter);

        AiOrchestrationResult result = await _orchestrator
            .ExecuteAsync(orchestrationRequest, cancellationToken)
            .ConfigureAwait(false);

        if (result.Status != AiContextStatus.Success)
        {
            return ScoutPlayerSearchResult.Failure(
                MapStatus(result.Status),
                result.ReasonCode,
                result.CorrelationId ?? correlationId);
        }

        return ScoutPlayerSearchResult.Success(
            result.Answer!,
            BuildEvidence(result.Sources),
            result.CorrelationId ?? correlationId,
            result.ProviderRequestId);
    }

    public async Task<ScoutReportSummaryResult> SummarizeReportsAsync(
        ScoutReportSummaryRequest? request,
        CancellationToken cancellationToken = default)
    {
        Guid? correlationId = NormalizeCorrelationId(request?.CorrelationId);
        if (request is null
            || request.CorrelationId == Guid.Empty
            || request.PlayerId == Guid.Empty
            || request.MaxReports <= 0
            || request.MaxReports > MaximumReportLimit)
        {
            return ScoutReportSummaryResult.Failure(ScoutAiStatus.InvalidRequest, "invalid_request", correlationId: correlationId);
        }

        if (cancellationToken.IsCancellationRequested)
            return ScoutReportSummaryResult.Failure(ScoutAiStatus.Cancelled, "cancelled", request.PlayerId, correlationId);

        var orchestrationRequest = new AiOrchestrationRequest(
            Operation: AiOrchestrationOperation.ScoutingReportSummary,
            Resource: new AiResourceDescriptor(
                PlayerId: request.PlayerId,
                ResourceType: "ScoutingReport",
                ResourceId: request.PlayerId),
            ResourceIds: new[] { request.PlayerId },
            Prompt: $"Synthèse des {request.MaxReports} derniers rapports de scouting du joueur.",
            CorrelationId: correlationId,
            MaxItems: request.MaxReports);

        AiOrchestrationResult result = await _orchestrator
            .ExecuteAsync(orchestrationRequest, cancellationToken)
            .ConfigureAwait(false);

        if (result.Status != AiContextStatus.Success)
        {
            return ScoutReportSummaryResult.Failure(
                MapStatus(result.Status),
                result.ReasonCode,
                request.PlayerId,
                result.CorrelationId ?? correlationId);
        }

        return ScoutReportSummaryResult.Success(
            request.PlayerId,
            result.Answer!,
            BuildEvidence(result.Sources),
            result.CorrelationId ?? correlationId,
            result.ProviderRequestId);
    }

    public async Task<ScoutPlayerComparisonResult> ComparePlayersAsync(
        ScoutPlayerComparisonRequest? request,
        CancellationToken cancellationToken = default)
    {
        Guid? correlationId = NormalizeCorrelationId(request?.CorrelationId);
        if (request is null
            || request.CorrelationId == Guid.Empty
            || request.PlayerIds is null
            || request.PlayerIds.Count < MinimumComparisonPlayers
            || request.PlayerIds.Count > MaximumComparisonPlayers
            || request.PlayerIds.Any(static id => id == Guid.Empty)
            || (request.FocusPrompt is not null && request.FocusPrompt.Length > MaximumQueryLength))
        {
            return ScoutPlayerComparisonResult.Failure(ScoutAiStatus.InvalidRequest, "invalid_request", correlationId: correlationId);
        }

        Guid[] distinctPlayerIds = request.PlayerIds.Distinct().ToArray();
        if (distinctPlayerIds.Length < MinimumComparisonPlayers)
        {
            return ScoutPlayerComparisonResult.Failure(
                ScoutAiStatus.InvalidRequest,
                "duplicate_player_ids",
                distinctPlayerIds,
                correlationId);
        }

        if (cancellationToken.IsCancellationRequested)
            return ScoutPlayerComparisonResult.Failure(ScoutAiStatus.Cancelled, "cancelled", distinctPlayerIds, correlationId);

        string prompt = string.IsNullOrWhiteSpace(request.FocusPrompt)
            ? "Comparer les joueurs sélectionnés à partir de leurs profils et statistiques par 90 minutes."
            : request.FocusPrompt.Trim();

        var orchestrationRequest = new AiOrchestrationRequest(
            Operation: AiOrchestrationOperation.PlayerComparison,
            Resource: new AiResourceDescriptor(ResourceType: "PlayerComparison"),
            ResourceIds: distinctPlayerIds,
            Prompt: prompt,
            CorrelationId: correlationId);

        AiOrchestrationResult result = await _orchestrator
            .ExecuteAsync(orchestrationRequest, cancellationToken)
            .ConfigureAwait(false);

        if (result.Status != AiContextStatus.Success)
        {
            ScoutAiStatus mappedStatus = result.Status == AiContextStatus.NoData
                ? ScoutAiStatus.InsufficientData
                : MapStatus(result.Status);

            return ScoutPlayerComparisonResult.Failure(
                mappedStatus,
                result.ReasonCode,
                distinctPlayerIds,
                result.CorrelationId ?? correlationId);
        }

        return ScoutPlayerComparisonResult.Success(
            distinctPlayerIds,
            result.Answer!,
            BuildEvidence(result.Sources),
            result.CorrelationId ?? correlationId,
            result.ProviderRequestId);
    }

    public async Task<AssistantResponse> AskAsync(
        string prompt,
        AssistantContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > MaximumQueryLength)
        {
            return new AssistantResponse(
                Summary: "Requête invalide.",
                Sources: Array.Empty<string>(),
                RequiresHumanApproval: false);
        }

        // Ne jamais utiliser context.RequesterRole : la capacité et le périmètre sont vérifiés
        // exclusivement par l'orchestrateur et le Context Engine.
        var orchestrationRequest = new AiOrchestrationRequest(
            Operation: AiOrchestrationOperation.PlayerSearch,
            Resource: new AiResourceDescriptor(
                OrganizationId: context.OrganizationId == Guid.Empty ? null : context.OrganizationId,
                PlayerId: context.PlayerId == Guid.Empty ? null : context.PlayerId,
                ResourceType: "Player",
                ResourceId: context.PlayerId == Guid.Empty ? null : context.PlayerId),
            ResourceIds: context.PlayerId is { } playerId && playerId != Guid.Empty ? new[] { playerId } : null,
            Prompt: prompt.Trim());

        AiOrchestrationResult result = await _orchestrator
            .ExecuteAsync(orchestrationRequest, cancellationToken)
            .ConfigureAwait(false);

        if (result.Status != AiContextStatus.Success)
        {
            return new AssistantResponse(
                Summary: $"Opération non disponible ({result.Status}).",
                Sources: Array.Empty<string>(),
                RequiresHumanApproval: false);
        }

        string[] sources = result.Sources
            .Select(static s => s.ResourceId.HasValue ? $"{s.SourceType}:{s.ResourceId.Value:D}" : s.SourceType ?? "Unknown")
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return new AssistantResponse(
            Summary: result.Answer!,
            Sources: sources,
            RequiresHumanApproval: false);
    }

    private static bool IsValidSearchCriteria(ScoutPlayerSearchCriteria? criteria, out bool hasAnyCriterion)
    {
        if (criteria is null)
        {
            hasAnyCriterion = false;
            return true;
        }

        if ((criteria.NameContains is not null && criteria.NameContains.Length > MaximumNameFilterLength)
            || criteria.ClubId == Guid.Empty
            || (criteria.PrimaryPosition is not null && criteria.PrimaryPosition.Length > MaximumPositionFilterLength)
            || (criteria.Status.HasValue && !Enum.IsDefined(criteria.Status.Value)))
        {
            hasAnyCriterion = false;
            return false;
        }

        hasAnyCriterion = !string.IsNullOrWhiteSpace(criteria.NameContains)
            || criteria.ClubId.HasValue
            || !string.IsNullOrWhiteSpace(criteria.PrimaryPosition)
            || criteria.Status.HasValue;
        return true;
    }

    private static Guid? NormalizeCorrelationId(Guid? correlationId) =>
        correlationId == Guid.Empty ? null : correlationId;

    private static IReadOnlyList<ScoutAiEvidenceReference> BuildEvidence(IReadOnlyList<AiContextSource> sources) =>
        sources.Select(ScoutAiEvidenceReference.FromContextSource).ToArray();

    private static ScoutAiStatus MapStatus(AiContextStatus status) => status switch
    {
        AiContextStatus.Success => ScoutAiStatus.Success,
        AiContextStatus.NoData => ScoutAiStatus.NoData,
        AiContextStatus.Denied => ScoutAiStatus.Denied,
        AiContextStatus.InvalidRequest => ScoutAiStatus.InvalidRequest,
        AiContextStatus.Unavailable => ScoutAiStatus.Unavailable,
        AiContextStatus.Cancelled => ScoutAiStatus.Cancelled,
        _ => ScoutAiStatus.Error
    };
}
