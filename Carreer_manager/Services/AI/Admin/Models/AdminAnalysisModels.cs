using System.Collections.ObjectModel;

namespace Carreer_manager.Services.AI.Admin.Models;

public enum AdminFindingSeverity
{
    Info,
    Low,
    Medium,
    High,
    Critical
}

public enum AdminConfidenceLevel
{
    Low,
    Medium,
    High
}

public enum AdminAnomalyClassification
{
    ConfirmedAnomaly,
    Suspicion,
    InsufficientInformation
}

public sealed record AdminEvidenceReference(
    string ResourceType,
    Guid? ResourceId,
    string FieldOrCriterion,
    string? ObservedValue = null,
    DateTimeOffset? SourceTimestamp = null);

public sealed record AdminAnalysisFinding(
    Guid ResultId,
    string FindingType,
    AdminFindingSeverity Severity,
    AdminConfidenceLevel Confidence,
    string Explanation,
    IReadOnlyList<Guid> AffectedResourceIds,
    IReadOnlyList<AdminEvidenceReference> Evidence,
    AdminAnomalyClassification? AnomalyClassification = null,
    string? Recommendation = null,
    AdminProposedCorrection? ProposedCorrection = null);

public sealed class AdminAnalysisResult
{
    private AdminAnalysisResult(
        AdminOperationStatus status,
        IReadOnlyList<AdminAnalysisFinding> findings,
        string reasonCode)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        ArgumentNullException.ThrowIfNull(findings);
        if (status != AdminOperationStatus.Success && findings.Count > 0)
            throw new ArgumentException("Un résultat non Success ne peut pas contenir de constats.", nameof(findings));

        Status = status;
        Findings = new ReadOnlyCollection<AdminAnalysisFinding>(findings.ToArray());
        ReasonCode = reasonCode;
    }

    public AdminOperationStatus Status { get; }
    public IReadOnlyList<AdminAnalysisFinding> Findings { get; }
    public string ReasonCode { get; }

    public static AdminAnalysisResult Success(
        IReadOnlyList<AdminAnalysisFinding> findings,
        string reasonCode = "analysis_completed") =>
        new(AdminOperationStatus.Success, findings, reasonCode);

    public static AdminAnalysisResult Failure(AdminOperationStatus status, string reasonCode) =>
        new(status, Array.Empty<AdminAnalysisFinding>(), reasonCode);
}

public sealed class AdminAuditResponse
{
    private AdminAuditResponse(
        AdminOperationStatus status,
        string? summary,
        IReadOnlyList<AdminAnalysisFinding> findings,
        IReadOnlyList<AdminAuditTicket> createdTickets,
        string reasonCode,
        Guid? correlationId,
        string? providerRequestId)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        ArgumentNullException.ThrowIfNull(findings);
        ArgumentNullException.ThrowIfNull(createdTickets);
        if (correlationId == Guid.Empty)
            throw new ArgumentException("CorrelationId invalide.", nameof(correlationId));
        if (status != AdminOperationStatus.Success && (summary is not null || findings.Count > 0 || createdTickets.Count > 0 || providerRequestId is not null))
            throw new ArgumentException("Un résultat non Success ne peut pas contenir de données ou de tickets.");

        Status = status;
        Summary = summary;
        Findings = new ReadOnlyCollection<AdminAnalysisFinding>(findings.ToArray());
        CreatedTickets = new ReadOnlyCollection<AdminAuditTicket>(createdTickets.ToArray());
        ReasonCode = reasonCode;
        CorrelationId = correlationId;
        ProviderRequestId = providerRequestId;
    }

    public AdminOperationStatus Status { get; }
    public string? Summary { get; }
    public IReadOnlyList<AdminAnalysisFinding> Findings { get; }
    public IReadOnlyList<AdminAuditTicket> CreatedTickets { get; }
    public string ReasonCode { get; }
    public Guid? CorrelationId { get; }
    public string? ProviderRequestId { get; }

    public static AdminAuditResponse Success(
        string summary,
        IReadOnlyList<AdminAnalysisFinding> findings,
        IReadOnlyList<AdminAuditTicket> createdTickets,
        Guid? correlationId = null,
        string? providerRequestId = null,
        string reasonCode = "admin_audit_completed") =>
        new(AdminOperationStatus.Success, summary, findings, createdTickets, reasonCode, correlationId, providerRequestId);

    public static AdminAuditResponse Failure(
        AdminOperationStatus status,
        string reasonCode,
        Guid? correlationId = null) =>
        new(status, null, Array.Empty<AdminAnalysisFinding>(), Array.Empty<AdminAuditTicket>(), reasonCode, correlationId, null);
}
