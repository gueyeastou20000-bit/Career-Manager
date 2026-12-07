using Carreer_manager.Services.AI.Admin.Models;

namespace Carreer_manager.Services.AI.Admin.Models;

/// <summary>
/// Entrée de journalisation administrative.
/// Ne doit jamais contenir de clé API, secret ou donnée personnelle inutile.
/// </summary>
public sealed record AdminAuditLogEntry(
    Guid? CorrelationId,
    Guid? ActorUserId,
    string OperationType,
    string? ResourceType,
    Guid? ResourceId,
    AdminOperationStatus Outcome,
    DateTimeOffset OccurredAt,
    AdminValidationDecision? HumanDecision = null,
    string? ErrorCode = null);
