using System.Collections.ObjectModel;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;

namespace Carreer_manager.Services.AI.Orchestration;

/// <summary>Closed set of supported tasks. Each operation is mapped server-side to a capability.</summary>
public enum AiOrchestrationOperation
{
    PlayerSearch,
    PlayerComparison,
    ScoutingReportSummary,
    DataAnomalySummary,
    DuplicateCandidateAssessment,
    AuditLogSummary,
    ManagerTeamAnalysis
}

/// <summary>Caller intent only; it does not carry a role or authorization decision.</summary>
public sealed record AiOrchestrationRequest(
    AiOrchestrationOperation Operation,
    AiResourceDescriptor? Resource,
    IReadOnlyList<Guid>? ResourceIds,
    string? Prompt,
    Guid? CorrelationId = null,
    int? MaxItems = null,
    AiPlayerSearchFilter? SearchFilter = null);

public interface IAiOrchestrator
{
    Task<AiOrchestrationResult> ExecuteAsync(
        AiOrchestrationRequest? request,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Structured outcome. Only Success may contain an answer or provider request identifier.
/// Failure reasons are stable codes and never provider exception text.
/// </summary>
public sealed class AiOrchestrationResult
{
    private AiOrchestrationResult(
        AiContextStatus status,
        string? answer,
        string reasonCode,
        Guid? correlationId,
        string? providerRequestId,
        IReadOnlyList<AiContextSource>? sources = null)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        if (correlationId == Guid.Empty)
            throw new ArgumentException("L'identifiant de corrélation est invalide.", nameof(correlationId));
        if (!IsSafeCode(reasonCode))
            throw new ArgumentException("Le code de résultat doit être stable et non descriptif.", nameof(reasonCode));
        if (status == AiContextStatus.Success && string.IsNullOrWhiteSpace(answer))
            throw new ArgumentException("Un résultat Success doit contenir une réponse.", nameof(answer));
        if (status != AiContextStatus.Success && (answer is not null || providerRequestId is not null || (sources is not null && sources.Count != 0)))
            throw new ArgumentException("Un résultat non Success ne peut pas contenir de réponse provider.");

        Status = status;
        Answer = answer;
        ReasonCode = reasonCode;
        CorrelationId = correlationId;
        ProviderRequestId = providerRequestId;
        Sources = new ReadOnlyCollection<AiContextSource>(
            sources is null ? Array.Empty<AiContextSource>() : sources.Where(static s => s is not null).ToArray());
    }

    public AiContextStatus Status { get; }
    public string? Answer { get; }
    public string ReasonCode { get; }
    public Guid? CorrelationId { get; }
    public string? ProviderRequestId { get; }
    public IReadOnlyList<AiContextSource> Sources { get; }

    internal static AiOrchestrationResult FromContext(AiContextResult context) =>
        new(context.Status, null, context.ReasonCode, context.CorrelationId, null);

    internal static AiOrchestrationResult Success(
        string answer,
        Guid? correlationId,
        string? providerRequestId,
        IReadOnlyList<AiContextSource>? sources = null) =>
        new(AiContextStatus.Success, answer, "answer_generated", correlationId, providerRequestId, sources);

    internal static AiOrchestrationResult Failure(
        AiContextStatus status,
        string reasonCode,
        Guid? correlationId) =>
        new(status, null, reasonCode, correlationId, null);

    private static bool IsSafeCode(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length <= 64
        && value[0] is >= 'a' and <= 'z'
        && value.All(static character => character is >= 'a' and <= 'z' or >= '0' and <= '9' or '_');
}
