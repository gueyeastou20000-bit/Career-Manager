using System.Collections.ObjectModel;
using Carreer_manager.Enums;
using Carreer_manager.Services.AI.Context;

namespace Carreer_manager.Services.AI;

public enum ScoutAiStatus
{
    Success,
    NoData,
    InsufficientData,
    Denied,
    InvalidRequest,
    Unavailable,
    Cancelled,
    Error
}

/// <summary>
/// Référence de preuve applicative issue des données autorisées et du Context Engine.
/// Jamais construite à partir de la réponse textuelle du LLM.
/// </summary>
public sealed record ScoutAiEvidenceReference(
    string SourceType,
    Guid? ResourceId = null,
    DateTimeOffset? SourceTimestamp = null)
{
    internal static ScoutAiEvidenceReference FromContextSource(AiContextSource source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return new ScoutAiEvidenceReference(
            string.IsNullOrWhiteSpace(source.SourceType) ? "Unknown" : source.SourceType,
            source.ResourceId,
            source.SourceTimestamp);
    }
}

/// <summary>
/// Critères explicites et bornés de filtrage SQL des joueurs.
/// Séparés de toute formulation en langage naturel destinée au LLM.
/// </summary>
public sealed record ScoutPlayerSearchCriteria(
    string? NameContains = null,
    Guid? ClubId = null,
    string? PrimaryPosition = null,
    ValidationStatus? Status = null);

public sealed record ScoutPlayerSearchRequest(
    ScoutPlayerSearchCriteria? Criteria = null,
    string? NaturalLanguagePrompt = null,
    int Limit = 10,
    Guid? CorrelationId = null);

public sealed record ScoutReportSummaryRequest(
    Guid PlayerId,
    int MaxReports = 10,
    Guid? CorrelationId = null);

public sealed record ScoutPlayerComparisonRequest(
    IReadOnlyList<Guid> PlayerIds,
    string? FocusPrompt = null,
    Guid? CorrelationId = null);

public sealed class ScoutPlayerSearchResult
{
    private ScoutPlayerSearchResult(
        ScoutAiStatus status,
        string? summary,
        IReadOnlyList<ScoutAiEvidenceReference> evidence,
        string reasonCode,
        Guid? correlationId,
        string? providerRequestId)
    {
        ScoutResultValidation.Validate(status, summary, evidence, reasonCode, correlationId, providerRequestId);
        Status = status;
        Summary = summary;
        Evidence = new ReadOnlyCollection<ScoutAiEvidenceReference>(evidence.ToArray());
        ReasonCode = reasonCode;
        CorrelationId = correlationId;
        ProviderRequestId = providerRequestId;
    }

    public ScoutAiStatus Status { get; }
    public string? Summary { get; }
    public IReadOnlyList<ScoutAiEvidenceReference> Evidence { get; }
    public string ReasonCode { get; }
    public Guid? CorrelationId { get; }
    public string? ProviderRequestId { get; }

    public static ScoutPlayerSearchResult Success(
        string summary,
        IReadOnlyList<ScoutAiEvidenceReference> evidence,
        Guid? correlationId = null,
        string? providerRequestId = null,
        string reasonCode = "player_search_completed") =>
        new(ScoutAiStatus.Success, summary, evidence, reasonCode, correlationId, providerRequestId);

    public static ScoutPlayerSearchResult Failure(
        ScoutAiStatus status,
        string reasonCode,
        Guid? correlationId = null) =>
        new(status, null, Array.Empty<ScoutAiEvidenceReference>(), reasonCode, correlationId, null);
}

public sealed class ScoutReportSummaryResult
{
    private ScoutReportSummaryResult(
        ScoutAiStatus status,
        Guid? playerId,
        string? summary,
        IReadOnlyList<ScoutAiEvidenceReference> evidence,
        string reasonCode,
        Guid? correlationId,
        string? providerRequestId)
    {
        ScoutResultValidation.Validate(status, summary, evidence, reasonCode, correlationId, providerRequestId);
        if (playerId == Guid.Empty)
            throw new ArgumentException("L'identifiant du joueur est invalide.", nameof(playerId));

        Status = status;
        PlayerId = playerId;
        Summary = summary;
        Evidence = new ReadOnlyCollection<ScoutAiEvidenceReference>(evidence.ToArray());
        ReasonCode = reasonCode;
        CorrelationId = correlationId;
        ProviderRequestId = providerRequestId;
    }

    public ScoutAiStatus Status { get; }
    public Guid? PlayerId { get; }
    public string? Summary { get; }
    public IReadOnlyList<ScoutAiEvidenceReference> Evidence { get; }
    public string ReasonCode { get; }
    public Guid? CorrelationId { get; }
    public string? ProviderRequestId { get; }

    public static ScoutReportSummaryResult Success(
        Guid playerId,
        string summary,
        IReadOnlyList<ScoutAiEvidenceReference> evidence,
        Guid? correlationId = null,
        string? providerRequestId = null,
        string reasonCode = "report_summary_completed") =>
        new(ScoutAiStatus.Success, playerId, summary, evidence, reasonCode, correlationId, providerRequestId);

    public static ScoutReportSummaryResult Failure(
        ScoutAiStatus status,
        string reasonCode,
        Guid? playerId = null,
        Guid? correlationId = null) =>
        new(status, playerId == Guid.Empty ? null : playerId, null, Array.Empty<ScoutAiEvidenceReference>(), reasonCode, correlationId, null);
}

public sealed class ScoutPlayerComparisonResult
{
    private ScoutPlayerComparisonResult(
        ScoutAiStatus status,
        IReadOnlyList<Guid> playerIds,
        string? comparisonSummary,
        IReadOnlyList<ScoutAiEvidenceReference> evidence,
        string reasonCode,
        Guid? correlationId,
        string? providerRequestId)
    {
        ScoutResultValidation.Validate(status, comparisonSummary, evidence, reasonCode, correlationId, providerRequestId);
        ArgumentNullException.ThrowIfNull(playerIds);

        Status = status;
        PlayerIds = new ReadOnlyCollection<Guid>(playerIds.ToArray());
        ComparisonSummary = comparisonSummary;
        Evidence = new ReadOnlyCollection<ScoutAiEvidenceReference>(evidence.ToArray());
        ReasonCode = reasonCode;
        CorrelationId = correlationId;
        ProviderRequestId = providerRequestId;
    }

    public ScoutAiStatus Status { get; }
    public IReadOnlyList<Guid> PlayerIds { get; }
    public string? ComparisonSummary { get; }
    public IReadOnlyList<ScoutAiEvidenceReference> Evidence { get; }
    public string ReasonCode { get; }
    public Guid? CorrelationId { get; }
    public string? ProviderRequestId { get; }

    public static ScoutPlayerComparisonResult Success(
        IReadOnlyList<Guid> playerIds,
        string comparisonSummary,
        IReadOnlyList<ScoutAiEvidenceReference> evidence,
        Guid? correlationId = null,
        string? providerRequestId = null,
        string reasonCode = "player_comparison_completed") =>
        new(ScoutAiStatus.Success, playerIds, comparisonSummary, evidence, reasonCode, correlationId, providerRequestId);

    public static ScoutPlayerComparisonResult Failure(
        ScoutAiStatus status,
        string reasonCode,
        IReadOnlyList<Guid>? playerIds = null,
        Guid? correlationId = null) =>
        new(status, playerIds ?? Array.Empty<Guid>(), null, Array.Empty<ScoutAiEvidenceReference>(), reasonCode, correlationId, null);
}

internal static class ScoutResultValidation
{
    public static void Validate(
        ScoutAiStatus status,
        string? summary,
        IReadOnlyList<ScoutAiEvidenceReference> evidence,
        string reasonCode,
        Guid? correlationId,
        string? providerRequestId)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        ArgumentNullException.ThrowIfNull(evidence);
        if (correlationId == Guid.Empty)
            throw new ArgumentException("L'identifiant de corrélation est invalide.", nameof(correlationId));
        if (!IsSafeCode(reasonCode))
            throw new ArgumentException("Le code de résultat doit être stable et non descriptif.", nameof(reasonCode));
        if (status == ScoutAiStatus.Success && string.IsNullOrWhiteSpace(summary))
            throw new ArgumentException("Un résultat Success doit contenir une synthèse.", nameof(summary));
        if (status != ScoutAiStatus.Success && (summary is not null || providerRequestId is not null || evidence.Count != 0))
            throw new ArgumentException("Un résultat non Success ne peut pas contenir de contenu ou de preuve.");
    }

    private static bool IsSafeCode(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length <= 64
        && value[0] is >= 'a' and <= 'z'
        && value.All(static character => character is >= 'a' and <= 'z' or >= '0' and <= '9' or '_');
}
