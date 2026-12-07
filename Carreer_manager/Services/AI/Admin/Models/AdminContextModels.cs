using System.Collections.ObjectModel;
using Carreer_manager.Enums;

namespace Carreer_manager.Services.AI.Admin.Models;

public enum AdminOperationStatus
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

public enum AdminAuditType
{
    DataQuality,
    AnomalyDetection,
    DuplicateAssessment,
    AccessLogSummary
}

public enum AdminDataAccessStatus
{
    Success,
    NoData,
    Denied,
    Unavailable,
    InvalidRequest,
    Cancelled,
    Error
}

/// <summary>
/// Contexte de la demande administrative.
/// Le rôle éventuellement transmis par l'interface (<see cref="ClaimedRole"/>) n'est jamais
/// une preuve d'autorisation ; l'identité réelle est résolue via ICurrentIdentityProvider.
/// </summary>
public sealed record AdminAuditContext(
    Guid RequesterId,
    UserRole? ClaimedRole = null,
    Guid? OrganizationId = null,
    Guid? ClubId = null,
    Guid? CorrelationId = null,
    DateTimeOffset? RequestedAt = null);

public sealed record AdminPagination(int PageSize = 20, int Offset = 0)
{
    public const int MaxPageSize = 50;
    public const int MaxOffset = 1000;

    public bool IsValid() =>
        PageSize > 0 && PageSize <= MaxPageSize && Offset >= 0 && Offset <= MaxOffset;
}

public sealed record AdminAuditFilter(
    string? ResourceType = null,
    DateTimeOffset? FromDate = null,
    DateTimeOffset? ToDate = null,
    IReadOnlyList<string>? AllowedFields = null);

public sealed record AdminAuditRequest(
    AdminAuditType AuditType,
    AdminAuditContext Context,
    IReadOnlyList<Guid>? TargetResourceIds = null,
    AdminAuditFilter? Filter = null,
    AdminPagination? Pagination = null,
    string? Prompt = null);

public sealed record AdminAuditRecord(
    string ResourceType,
    Guid ResourceId,
    IReadOnlyDictionary<string, string?> Fields,
    DateTimeOffset? SourceTimestamp = null);

public sealed class AdminDataAccessResult
{
    private AdminDataAccessResult(
        AdminDataAccessStatus status,
        IReadOnlyList<AdminAuditRecord> records,
        bool hasMore,
        string reasonCode)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status));
        ArgumentNullException.ThrowIfNull(records);
        if (string.IsNullOrWhiteSpace(reasonCode))
            throw new ArgumentException("Le code de résultat est obligatoire.", nameof(reasonCode));
        if (status != AdminDataAccessStatus.Success && records.Count > 0)
            throw new ArgumentException("Un résultat non Success ne peut pas contenir de données.", nameof(records));

        Status = status;
        Records = new ReadOnlyCollection<AdminAuditRecord>(records.ToArray());
        HasMore = hasMore;
        ReasonCode = reasonCode;
    }

    public AdminDataAccessStatus Status { get; }
    public IReadOnlyList<AdminAuditRecord> Records { get; }
    public bool HasMore { get; }
    public string ReasonCode { get; }

    public static AdminDataAccessResult Success(
        IReadOnlyList<AdminAuditRecord> records,
        bool hasMore = false,
        string reasonCode = "data_retrieved") =>
        new(AdminDataAccessStatus.Success, records, hasMore, reasonCode);

    public static AdminDataAccessResult Failure(AdminDataAccessStatus status, string reasonCode) =>
        new(status, Array.Empty<AdminAuditRecord>(), false, reasonCode);
}
