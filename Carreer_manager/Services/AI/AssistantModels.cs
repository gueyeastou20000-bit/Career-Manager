using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Services.AI;

public sealed record AssistantContext(
    Guid RequesterUserId,
    UserRole RequesterRole,
    Guid? OrganizationId = null,
    Guid? PlayerId = null
);

public sealed record AssistantResponse(
    string Summary,
    IReadOnlyList<string> Sources,
    bool RequiresHumanApproval = false
);

public sealed record PlayerComparisonResult(
    IReadOnlyList<Guid> PlayerIds,
    string ComparisonSummary,
    IReadOnlyList<string> Highlights
);

public sealed record DuplicateMergeProposal(
    Guid PrimaryPlayerId,
    Guid DuplicatePlayerId,
    double SimilarityScore,
    string Reason
);

public sealed record AuditSummaryResult(
    DateOnly FromDate,
    DateOnly ToDate,
    int TotalEvents,
    string Summary
);
