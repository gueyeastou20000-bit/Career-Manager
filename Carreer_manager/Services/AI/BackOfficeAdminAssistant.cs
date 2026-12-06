using Carreer_manager.Services.AI.Admin.Contracts;
using Carreer_manager.Services.AI.Admin.Models;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;
using Carreer_manager.Services.AI.Orchestration;

namespace Carreer_manager.Services.AI;

/// <summary>
/// Assistant administrateur BackOffice.
/// Ne s'appuie jamais sur le rôle déclaré dans la requête, n'accède jamais directement à SQLite,
/// passe systématiquement par le Context Engine / l'Orchestrator et ne crée que des propositions
/// soumises à validation humaine.
/// </summary>
public sealed class BackOfficeAdminAssistant : IBackOfficeAdminAssistant, IAssistantService
{
    private const int MaximumPromptLength = 512;

    private readonly ICurrentIdentityProvider _identityProvider;
    private readonly AiAuthorizationService _authorizationService;
    private readonly IAiContextResourceAuthorizer _resourceAuthorizer;
    private readonly IAdminAuditDataProvider _dataProvider;
    private readonly IDataQualityAnalyzer _qualityAnalyzer;
    private readonly IAnomalyDetectionService _anomalyDetectionService;
    private readonly IAdminAuditTicketRepository _ticketRepository;
    private readonly IAiOrchestrator _orchestrator;
    private readonly IAdminAuditLogger _auditLogger;

    public BackOfficeAdminAssistant(
        ICurrentIdentityProvider identityProvider,
        AiAuthorizationService authorizationService,
        IAiContextResourceAuthorizer resourceAuthorizer,
        IAdminAuditDataProvider dataProvider,
        IDataQualityAnalyzer qualityAnalyzer,
        IAnomalyDetectionService anomalyDetectionService,
        IAdminAuditTicketRepository ticketRepository,
        IAiOrchestrator orchestrator,
        IAdminAuditLogger auditLogger)
    {
        _identityProvider = identityProvider ?? throw new ArgumentNullException(nameof(identityProvider));
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _resourceAuthorizer = resourceAuthorizer ?? throw new ArgumentNullException(nameof(resourceAuthorizer));
        _dataProvider = dataProvider ?? throw new ArgumentNullException(nameof(dataProvider));
        _qualityAnalyzer = qualityAnalyzer ?? throw new ArgumentNullException(nameof(qualityAnalyzer));
        _anomalyDetectionService = anomalyDetectionService ?? throw new ArgumentNullException(nameof(anomalyDetectionService));
        _ticketRepository = ticketRepository ?? throw new ArgumentNullException(nameof(ticketRepository));
        _orchestrator = orchestrator ?? throw new ArgumentNullException(nameof(orchestrator));
        _auditLogger = auditLogger ?? throw new ArgumentNullException(nameof(auditLogger));
    }

    public async Task<AdminAuditResponse> RunAuditAsync(
        AdminAuditRequest? request,
        CancellationToken cancellationToken = default)
    {
        Guid? correlationId = request?.Context?.CorrelationId == Guid.Empty ? null : request?.Context?.CorrelationId;

        if (!IsValidRequest(request))
            return AdminAuditResponse.Failure(AdminOperationStatus.InvalidRequest, "invalid_request", correlationId);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            UserIdentity? identity = await _identityProvider
                .GetCurrentIdentityAsync(cancellationToken)
                .ConfigureAwait(false);

            if (identity is null || request!.Context.RequesterId != identity.UserId)
            {
                await SafeLogAsync(correlationId, identity?.UserId, request!.AuditType.ToString(), null, null, AdminOperationStatus.Denied, "requester_mismatch", cancellationToken).ConfigureAwait(false);
                return AdminAuditResponse.Failure(AdminOperationStatus.Denied, "requester_mismatch", correlationId);
            }

            AiPermission permission = MapPermission(request!.AuditType);
            AuthorizationDecision capability = _authorizationService.AuthorizeIdentity(identity, permission);
            if (!capability.IsAllowed || identity is null)
            {
                await SafeLogAsync(correlationId, identity?.UserId, request.AuditType.ToString(), request.Filter?.ResourceType, null, AdminOperationStatus.Denied, "access_denied", cancellationToken).ConfigureAwait(false);
                return AdminAuditResponse.Failure(AdminOperationStatus.Denied, "access_denied", correlationId);
            }

            var descriptor = new AiResourceDescriptor(
                OrganizationId: request.Context.OrganizationId,
                ClubId: request.Context.ClubId,
                ResourceType: string.IsNullOrWhiteSpace(request.Filter?.ResourceType) ? "AdminAudit" : request.Filter!.ResourceType);

            IReadOnlyList<Guid> targetIds = request.TargetResourceIds ?? Array.Empty<Guid>();
            AiContextResourceDecision resourceDecision = await _resourceAuthorizer
                .CheckAsync(identity, descriptor, targetIds, cancellationToken)
                .ConfigureAwait(false);

            if (resourceDecision.Access == AiContextResourceAccess.Denied)
            {
                await SafeLogAsync(correlationId, identity.UserId, request.AuditType.ToString(), descriptor.ResourceType, null, AdminOperationStatus.Denied, "resource_denied", cancellationToken).ConfigureAwait(false);
                return AdminAuditResponse.Failure(AdminOperationStatus.Denied, "resource_denied", correlationId);
            }

            if (resourceDecision.Access != AiContextResourceAccess.Allowed)
            {
                await SafeLogAsync(correlationId, identity.UserId, request.AuditType.ToString(), descriptor.ResourceType, null, AdminOperationStatus.Unavailable, "scope_unverifiable", cancellationToken).ConfigureAwait(false);
                return AdminAuditResponse.Failure(AdminOperationStatus.Unavailable, "scope_unverifiable", correlationId);
            }

            cancellationToken.ThrowIfCancellationRequested();
            AdminDataAccessResult dataResult = await _dataProvider
                .GetAuthorizedRecordsAsync(request, identity, cancellationToken)
                .ConfigureAwait(false);

            if (dataResult.Status != AdminDataAccessStatus.Success)
            {
                AdminOperationStatus mapped = MapDataStatus(dataResult.Status);
                await SafeLogAsync(correlationId, identity.UserId, request.AuditType.ToString(), descriptor.ResourceType, null, mapped, dataResult.ReasonCode, cancellationToken).ConfigureAwait(false);
                return AdminAuditResponse.Failure(mapped, dataResult.ReasonCode, correlationId);
            }

            if (dataResult.Records.Count == 0)
            {
                await SafeLogAsync(correlationId, identity.UserId, request.AuditType.ToString(), descriptor.ResourceType, null, AdminOperationStatus.NoData, "no_data", cancellationToken).ConfigureAwait(false);
                return AdminAuditResponse.Failure(AdminOperationStatus.NoData, "no_data", correlationId);
            }

            AdminAnalysisResult analysisResult = request.AuditType switch
            {
                AdminAuditType.DataQuality or AdminAuditType.DuplicateAssessment =>
                    await _qualityAnalyzer.AnalyzeAsync(dataResult.Records, cancellationToken).ConfigureAwait(false),
                AdminAuditType.AnomalyDetection =>
                    await _anomalyDetectionService.DetectAsync(dataResult.Records, cancellationToken).ConfigureAwait(false),
                _ => AdminAnalysisResult.Success(Array.Empty<AdminAnalysisFinding>(), "summary_only")
            };

            if (analysisResult.Status != AdminOperationStatus.Success)
            {
                await SafeLogAsync(correlationId, identity.UserId, request.AuditType.ToString(), descriptor.ResourceType, null, analysisResult.Status, analysisResult.ReasonCode, cancellationToken).ConfigureAwait(false);
                return AdminAuditResponse.Failure(analysisResult.Status, analysisResult.ReasonCode, correlationId);
            }

            string prompt = string.IsNullOrWhiteSpace(request.Prompt)
                ? $"Synthèse consultative de l'audit {request.AuditType}."
                : request.Prompt.Trim();

            var orchestrationRequest = new AiOrchestrationRequest(
                Operation: MapOrchestrationOperation(request.AuditType),
                Resource: descriptor,
                ResourceIds: request.TargetResourceIds,
                Prompt: prompt,
                CorrelationId: correlationId,
                MaxItems: (request.Pagination ?? new AdminPagination()).PageSize);

            AiOrchestrationResult orchestrationResult = await _orchestrator
                .ExecuteAsync(orchestrationRequest, cancellationToken)
                .ConfigureAwait(false);

            if (orchestrationResult.Status != AiContextStatus.Success)
            {
                AdminOperationStatus mapped = MapContextStatus(orchestrationResult.Status);
                await SafeLogAsync(correlationId, identity.UserId, request.AuditType.ToString(), descriptor.ResourceType, null, mapped, orchestrationResult.ReasonCode, cancellationToken).ConfigureAwait(false);
                return AdminAuditResponse.Failure(mapped, orchestrationResult.ReasonCode, correlationId);
            }

            // Les tickets représentent un résultat exploitable et ne doivent jamais être
            // créés avant la réussite de l'orchestration IA.
            var createdTickets = new List<AdminAuditTicket>();
            foreach (AdminAnalysisFinding finding in analysisResult.Findings)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (finding.Severity < AdminFindingSeverity.Medium && finding.ProposedCorrection is null)
                    continue;

                var ticket = new AdminAuditTicket
                {
                    Title = finding.FindingType,
                    Description = finding.Explanation,
                    Category = request.AuditType.ToString(),
                    Severity = finding.Severity,
                    Status = AdminAuditTicketStatus.PendingReview,
                    ResourceType = descriptor.ResourceType ?? "AdminAudit",
                    ResourceId = finding.AffectedResourceIds.FirstOrDefault(),
                    DetectedAt = DateTimeOffset.UtcNow,
                    DetectedBy = nameof(BackOfficeAdminAssistant),
                    Evidence = finding.Evidence,
                    ProposedCorrection = finding.ProposedCorrection,
                    ConfidenceScore = MapConfidenceScore(finding.Confidence),
                    CorrelationId = correlationId
                };

                createdTickets.Add(await _ticketRepository.CreateAsync(ticket, cancellationToken).ConfigureAwait(false));
            }

            if (!await SafeLogAsync(correlationId, identity.UserId, request.AuditType.ToString(), descriptor.ResourceType, null, AdminOperationStatus.Success, null, cancellationToken).ConfigureAwait(false))
                return AdminAuditResponse.Failure(AdminOperationStatus.Unavailable, "audit_log_unavailable", correlationId);
            return AdminAuditResponse.Success(
                orchestrationResult.Answer!,
                analysisResult.Findings,
                createdTickets,
                orchestrationResult.CorrelationId ?? correlationId,
                orchestrationResult.ProviderRequestId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return AdminAuditResponse.Failure(AdminOperationStatus.Cancelled, "cancelled", correlationId);
        }
        catch (Exception)
        {
            return AdminAuditResponse.Failure(AdminOperationStatus.Error, "admin_audit_error", correlationId);
        }
    }

    public async Task<AssistantResponse> AskAsync(
        string prompt,
        AssistantContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > MaximumPromptLength)
        {
            return new AssistantResponse(
                Summary: "Requête invalide.",
                Sources: Array.Empty<string>(),
                RequiresHumanApproval: true);
        }

        // Ne jamais utiliser context.RequesterRole : l'identité réelle est vérifiée côté serveur.
        var auditRequest = new AdminAuditRequest(
            AuditType: AdminAuditType.AccessLogSummary,
            Context: new AdminAuditContext(
                RequesterId: context.RequesterUserId,
                ClaimedRole: null,
                OrganizationId: context.OrganizationId == Guid.Empty ? null : context.OrganizationId,
                CorrelationId: Guid.NewGuid(),
                RequestedAt: DateTimeOffset.UtcNow),
            TargetResourceIds: context.PlayerId is { } id && id != Guid.Empty ? new[] { id } : null,
            Prompt: prompt.Trim());

        AdminAuditResponse response = await RunAuditAsync(auditRequest, cancellationToken).ConfigureAwait(false);

        if (response.Status != AdminOperationStatus.Success)
        {
            return new AssistantResponse(
                Summary: $"Opération non disponible ({response.Status}).",
                Sources: Array.Empty<string>(),
                RequiresHumanApproval: true);
        }

        return new AssistantResponse(
            Summary: response.Summary!,
            Sources: response.CreatedTickets.Select(static t => $"AdminAuditTicket:{t.Id:D}").ToArray(),
            RequiresHumanApproval: true);
    }

    private static bool IsValidRequest(AdminAuditRequest? request)
    {
        if (request is null
            || !Enum.IsDefined(request.AuditType)
            || request.Context is null
            || request.Context.RequesterId == Guid.Empty
            || request.Context.OrganizationId == Guid.Empty
            || request.Context.ClubId == Guid.Empty
            || request.Context.CorrelationId == Guid.Empty)
        {
            return false;
        }

        if (request.Pagination is not null && !request.Pagination.IsValid())
            return false;

        if (request.Prompt is not null && request.Prompt.Length > MaximumPromptLength)
            return false;

        if (request.TargetResourceIds is not null
            && (request.TargetResourceIds.Count == 0
                || request.TargetResourceIds.Count > AdminPagination.MaxPageSize
                || request.TargetResourceIds.Any(static id => id == Guid.Empty)))
        {
            return false;
        }

        return true;
    }

    private static AiPermission MapPermission(AdminAuditType auditType) => auditType switch
    {
        AdminAuditType.DataQuality or AdminAuditType.DuplicateAssessment => AiPermission.ProposeDuplicateMerges,
        AdminAuditType.AnomalyDetection => AiPermission.DetectDataAnomalies,
        AdminAuditType.AccessLogSummary => AiPermission.ReadAuditLogSummaries,
        _ => AiPermission.UseAdminAssistant
    };

    private static AiOrchestrationOperation MapOrchestrationOperation(AdminAuditType auditType) => auditType switch
    {
        AdminAuditType.DataQuality or AdminAuditType.DuplicateAssessment => AiOrchestrationOperation.DuplicateCandidateAssessment,
        AdminAuditType.AnomalyDetection => AiOrchestrationOperation.DataAnomalySummary,
        AdminAuditType.AccessLogSummary => AiOrchestrationOperation.AuditLogSummary,
        _ => AiOrchestrationOperation.AuditLogSummary
    };

    private static AdminOperationStatus MapDataStatus(AdminDataAccessStatus status) => status switch
    {
        AdminDataAccessStatus.NoData => AdminOperationStatus.NoData,
        AdminDataAccessStatus.Denied => AdminOperationStatus.Denied,
        AdminDataAccessStatus.Unavailable => AdminOperationStatus.Unavailable,
        AdminDataAccessStatus.InvalidRequest => AdminOperationStatus.InvalidRequest,
        AdminDataAccessStatus.Cancelled => AdminOperationStatus.Cancelled,
        _ => AdminOperationStatus.Error
    };

    private static AdminOperationStatus MapContextStatus(AiContextStatus status) => status switch
    {
        AiContextStatus.Success => AdminOperationStatus.Success,
        AiContextStatus.NoData => AdminOperationStatus.NoData,
        AiContextStatus.Denied => AdminOperationStatus.Denied,
        AiContextStatus.InvalidRequest => AdminOperationStatus.InvalidRequest,
        AiContextStatus.Unavailable => AdminOperationStatus.Unavailable,
        AiContextStatus.Cancelled => AdminOperationStatus.Cancelled,
        _ => AdminOperationStatus.Error
    };

    private static double MapConfidenceScore(AdminConfidenceLevel level) => level switch
    {
        AdminConfidenceLevel.Low => 0.35,
        AdminConfidenceLevel.Medium => 0.65,
        AdminConfidenceLevel.High => 0.90,
        _ => 0.50
    };

    private async Task<bool> SafeLogAsync(
        Guid? correlationId,
        Guid? actorUserId,
        string operationType,
        string? resourceType,
        Guid? resourceId,
        AdminOperationStatus outcome,
        string? errorCode,
        CancellationToken cancellationToken)
    {
        try
        {
            await _auditLogger.LogAsync(
                new AdminAuditLogEntry(
                    correlationId,
                    actorUserId,
                    operationType,
                    resourceType,
                    resourceId,
                    outcome,
                    DateTimeOffset.UtcNow,
                    null,
                    errorCode),
                cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // Aucun détail interne ne doit remonter depuis la journalisation. L'appelant
            // traite toutefois l'échec comme une dépendance indisponible.
            return false;
        }
    }
}
