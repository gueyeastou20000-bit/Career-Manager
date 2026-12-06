using System.Collections.ObjectModel;

namespace Carreer_manager.Services.AI.Admin.Models;

public enum AdminAuditTicketStatus
{
    PendingReview = 0,
    Approved = 1,
    Rejected = 2,
    RevisionRequested = 3,
    Applied = 4,
    Failed = 5,
    Cancelled = 6
}

public enum AdminValidationDecision
{
    Approve,
    Reject,
    RequestRevision
}

/// <summary>
/// Représentation structurée d'une proposition de correction.
/// Ne contient jamais de commande SQL arbitraire exécutable.
/// </summary>
public sealed record AdminProposedCorrection(
    IReadOnlyList<string> TargetFields,
    IReadOnlyDictionary<string, string?> InitialValues,
    IReadOnlyDictionary<string, string?> ProposedValues,
    string Justification);

public sealed record AdminTicketDecisionRecord(
    AdminAuditTicketStatus PreviousStatus,
    AdminAuditTicketStatus NewStatus,
    Guid ActorUserId,
    DateTimeOffset DecidedAt,
    string Justification);

public sealed class AdminAuditTicket
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public AdminFindingSeverity Severity { get; init; }
    public AdminAuditTicketStatus Status { get; set; } = AdminAuditTicketStatus.PendingReview;
    public string ResourceType { get; init; } = string.Empty;
    public Guid ResourceId { get; init; }
    public DateTimeOffset DetectedAt { get; init; } = DateTimeOffset.UtcNow;
    public string DetectedBy { get; init; } = string.Empty;
    public IReadOnlyList<AdminEvidenceReference> Evidence { get; init; } = Array.Empty<AdminEvidenceReference>();
    public AdminProposedCorrection? ProposedCorrection { get; init; }
    public double ConfidenceScore { get; init; }
    public Guid? CorrelationId { get; init; }
    public Guid? ReviewedBy { get; set; }
    public DateTimeOffset? ReviewedAt { get; set; }
    public string? ReviewComment { get; set; }
    public List<AdminTicketDecisionRecord> DecisionHistory { get; } = new();
}

public static class AdminTicketTransitions
{
    private static readonly IReadOnlyDictionary<AdminAuditTicketStatus, IReadOnlySet<AdminAuditTicketStatus>> Allowed =
        new Dictionary<AdminAuditTicketStatus, IReadOnlySet<AdminAuditTicketStatus>>
        {
            [AdminAuditTicketStatus.PendingReview] = new HashSet<AdminAuditTicketStatus>
            {
                AdminAuditTicketStatus.Approved,
                AdminAuditTicketStatus.Rejected,
                AdminAuditTicketStatus.RevisionRequested,
                AdminAuditTicketStatus.Cancelled
            },
            [AdminAuditTicketStatus.RevisionRequested] = new HashSet<AdminAuditTicketStatus>
            {
                AdminAuditTicketStatus.PendingReview,
                AdminAuditTicketStatus.Approved,
                AdminAuditTicketStatus.Rejected,
                AdminAuditTicketStatus.Cancelled
            },
            [AdminAuditTicketStatus.Approved] = new HashSet<AdminAuditTicketStatus>
            {
                AdminAuditTicketStatus.Applied,
                AdminAuditTicketStatus.Failed,
                AdminAuditTicketStatus.Cancelled
            },
            [AdminAuditTicketStatus.Rejected] = new HashSet<AdminAuditTicketStatus>(),
            [AdminAuditTicketStatus.Applied] = new HashSet<AdminAuditTicketStatus>(),
            [AdminAuditTicketStatus.Failed] = new HashSet<AdminAuditTicketStatus>(),
            [AdminAuditTicketStatus.Cancelled] = new HashSet<AdminAuditTicketStatus>()
        };

    public static bool CanTransition(AdminAuditTicketStatus from, AdminAuditTicketStatus to) =>
        Allowed.TryGetValue(from, out IReadOnlySet<AdminAuditTicketStatus>? targets) && targets.Contains(to);
}

public sealed record AdminTicketQuery(
    AdminAuditTicketStatus? Status = null,
    AdminFindingSeverity? Severity = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    AdminPagination? Pagination = null);

public sealed class AdminTicketPage
{
    public AdminTicketPage(IReadOnlyList<AdminAuditTicket> items, bool hasMore)
    {
        ArgumentNullException.ThrowIfNull(items);
        Items = new ReadOnlyCollection<AdminAuditTicket>(items.ToArray());
        HasMore = hasMore;
    }

    public IReadOnlyList<AdminAuditTicket> Items { get; }
    public bool HasMore { get; }
}

public sealed record AdminValidationDecisionRequest(
    Guid TicketId,
    AdminValidationDecision Decision,
    string Justification,
    Guid? CorrelationId = null);

public sealed record AdminValidationResult(
    AdminOperationStatus Status,
    AdminAuditTicket? Ticket,
    string ReasonCode);
