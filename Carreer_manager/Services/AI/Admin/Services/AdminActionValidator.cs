using Carreer_manager.Services.AI.Admin.Contracts;
using Carreer_manager.Services.AI.Admin.Models;
using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Admin.Services;

/// <summary>
/// Gère la validation humaine des tickets d'audit administratif.
/// N'exécute jamais automatiquement une correction approuvée.
/// </summary>
public sealed class AdminActionValidator : IAdminActionValidator
{
    private const int MaxJustificationLength = 1000;

    private readonly ICurrentIdentityProvider _identityProvider;
    private readonly AiAuthorizationService _authorizationService;
    private readonly IAdminAuditTicketRepository _ticketRepository;
    private readonly IAdminAuditLogger _auditLogger;

    public AdminActionValidator(
        ICurrentIdentityProvider identityProvider,
        AiAuthorizationService authorizationService,
        IAdminAuditTicketRepository ticketRepository,
        IAdminAuditLogger auditLogger)
    {
        _identityProvider = identityProvider ?? throw new ArgumentNullException(nameof(identityProvider));
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _ticketRepository = ticketRepository ?? throw new ArgumentNullException(nameof(ticketRepository));
        _auditLogger = auditLogger ?? throw new ArgumentNullException(nameof(auditLogger));
    }

    public async Task<AdminValidationResult> ValidateDecisionAsync(
        AdminValidationDecisionRequest? request,
        CancellationToken cancellationToken = default)
    {
        Guid? correlationId = request?.CorrelationId == Guid.Empty ? null : request?.CorrelationId;

        if (request is null
            || request.TicketId == Guid.Empty
            || request.CorrelationId == Guid.Empty
            || !Enum.IsDefined(request.Decision)
            || string.IsNullOrWhiteSpace(request.Justification)
            || request.Justification.Length > MaxJustificationLength)
        {
            return new AdminValidationResult(AdminOperationStatus.InvalidRequest, null, "invalid_request");
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            UserIdentity? identity = await _identityProvider
                .GetCurrentIdentityAsync(cancellationToken)
                .ConfigureAwait(false);

            AuthorizationDecision authDecision = _authorizationService.AuthorizeIdentity(
                identity,
                AiPermission.UseAdminAssistant);

            if (!authDecision.IsAllowed || identity is null)
            {
                await SafeLogAsync(correlationId, identity?.UserId, "TicketValidation", "AdminAuditTicket", request.TicketId, AdminOperationStatus.Denied, request.Decision, "access_denied", cancellationToken).ConfigureAwait(false);
                return new AdminValidationResult(AdminOperationStatus.Denied, null, "access_denied");
            }

            cancellationToken.ThrowIfCancellationRequested();
            AdminAuditTicket? ticket = await _ticketRepository
                .GetByIdAsync(request.TicketId, cancellationToken)
                .ConfigureAwait(false);

            if (ticket is null)
            {
                await SafeLogAsync(correlationId, identity.UserId, "TicketValidation", "AdminAuditTicket", request.TicketId, AdminOperationStatus.NoData, request.Decision, "ticket_not_found", cancellationToken).ConfigureAwait(false);
                return new AdminValidationResult(AdminOperationStatus.NoData, null, "ticket_not_found");
            }

            AdminAuditTicketStatus targetStatus = MapDecisionToStatus(request.Decision);
            if (!AdminTicketTransitions.CanTransition(ticket.Status, targetStatus))
            {
                await SafeLogAsync(correlationId, identity.UserId, "TicketValidation", "AdminAuditTicket", ticket.Id, AdminOperationStatus.InvalidRequest, request.Decision, "invalid_status_transition", cancellationToken).ConfigureAwait(false);
                return new AdminValidationResult(AdminOperationStatus.InvalidRequest, null, "invalid_status_transition");
            }

            var record = new AdminTicketDecisionRecord(
                ticket.Status,
                targetStatus,
                identity.UserId,
                DateTimeOffset.UtcNow,
                request.Justification.Trim());

            bool updated = await _ticketRepository
                .TryTransitionStatusAsync(ticket.Id, targetStatus, record, cancellationToken)
                .ConfigureAwait(false);

            if (!updated)
            {
                await SafeLogAsync(correlationId, identity.UserId, "TicketValidation", "AdminAuditTicket", ticket.Id, AdminOperationStatus.Error, request.Decision, "transition_failed", cancellationToken).ConfigureAwait(false);
                return new AdminValidationResult(AdminOperationStatus.Error, null, "transition_failed");
            }

            AdminAuditTicket? refreshed = await _ticketRepository
                .GetByIdAsync(ticket.Id, cancellationToken)
                .ConfigureAwait(false);

            await SafeLogAsync(correlationId, identity.UserId, "TicketValidation", "AdminAuditTicket", ticket.Id, AdminOperationStatus.Success, request.Decision, null, cancellationToken).ConfigureAwait(false);
            return new AdminValidationResult(AdminOperationStatus.Success, refreshed ?? ticket, "decision_recorded");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new AdminValidationResult(AdminOperationStatus.Cancelled, null, "cancelled");
        }
        catch (Exception)
        {
            return new AdminValidationResult(AdminOperationStatus.Error, null, "validation_error");
        }
    }

    private static AdminAuditTicketStatus MapDecisionToStatus(AdminValidationDecision decision) => decision switch
    {
        AdminValidationDecision.Approve => AdminAuditTicketStatus.Approved,
        AdminValidationDecision.Reject => AdminAuditTicketStatus.Rejected,
        AdminValidationDecision.RequestRevision => AdminAuditTicketStatus.RevisionRequested,
        _ => throw new ArgumentOutOfRangeException(nameof(decision))
    };

    private async Task SafeLogAsync(
        Guid? correlationId,
        Guid? actorUserId,
        string operationType,
        string resourceType,
        Guid resourceId,
        AdminOperationStatus outcome,
        AdminValidationDecision decision,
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
                    decision,
                    errorCode),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            // La journalisation ne doit pas divulguer d'erreur interne.
        }
    }
}
