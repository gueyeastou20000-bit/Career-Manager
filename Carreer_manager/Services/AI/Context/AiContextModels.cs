using System.Collections.ObjectModel;
using Carreer_manager.Enums;
using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Context;

public enum AiContextStatus
{
    Success,
    NoData,
    Denied,
    InvalidRequest,
    Unavailable,
    Cancelled,
    Error
}

public enum AiContextSensitivity
{
    Unclassified,
    Public,
    Internal,
    Confidential,
    PersonalData
}

public enum AiContextMalformedDataBehavior
{
    RejectContext,
    DropInvalidSectionOrField
}

/// <summary>
/// Explicit, bounded SQL search criteria for player discovery, separate from LLM prompt text.
/// </summary>
public sealed record AiPlayerSearchFilter(
    string? NameContains = null,
    Guid? ClubId = null,
    string? PrimaryPosition = null,
    ValidationStatus? Status = null);

/// <summary>
/// Request values identify desired resources only. They are never identity or authorization evidence.
/// </summary>
public sealed record AiContextRequest(
    AiPermission Permission,
    AiResourceDescriptor? Resource,
    IReadOnlyList<Guid>? ResourceIds = null,
    string? Query = null,
    Guid? CorrelationId = null,
    int? MaxItems = null,
    AiPlayerSearchFilter? SearchFilter = null);

/// <summary>Internal source provenance. Timestamps are optional and must not be fabricated.</summary>
public sealed record AiContextSource(
    string? SourceType,
    Guid? ResourceId = null,
    DateTimeOffset? SourceTimestamp = null);

/// <summary>
/// Structured candidate context. Source and sensitivity are internal metadata and must not be
/// serialized to the model unless an explicit, separately reviewed projection requires them.
/// </summary>
public sealed record AiContextSection(
    string? Category,
    IReadOnlyDictionary<string, string?>? Fields,
    AiContextSource? Source,
    AiContextSensitivity Sensitivity);

/// <summary>
/// Result invariant: only Success contains sections; all other states are section-free.
/// ReasonCode is a short stable code, never an exception message or diagnostic payload.
/// </summary>
public sealed class AiContextResult
{
    private AiContextResult(
        AiContextStatus status,
        IReadOnlyList<AiContextSection> sections,
        string reasonCode,
        Guid? correlationId)
    {
        if (correlationId == Guid.Empty)
            throw new ArgumentException("L'identifiant de corrélation est invalide.", nameof(correlationId));
        if (status == AiContextStatus.Success && sections.Count == 0)
            throw new ArgumentException("Un succès doit contenir au moins une section.", nameof(sections));
        if (status != AiContextStatus.Success && sections.Count != 0)
            throw new ArgumentException("Un résultat autre que Success ne peut pas contenir de sections.", nameof(sections));
        if (!IsSafeCode(reasonCode))
            throw new ArgumentException("Le code de résultat doit être un identifiant stable et non descriptif.", nameof(reasonCode));

        Status = status;
        Sections = new ReadOnlyCollection<AiContextSection>(sections.ToArray());
        ReasonCode = reasonCode;
        CorrelationId = correlationId;
    }

    public AiContextStatus Status { get; }
    public IReadOnlyList<AiContextSection> Sections { get; }
    public string ReasonCode { get; }
    public Guid? CorrelationId { get; }

    public static AiContextResult Success(
        IEnumerable<AiContextSection> sections,
        Guid? correlationId = null,
        string reasonCode = "context_built")
    {
        ArgumentNullException.ThrowIfNull(sections);
        AiContextSection[] snapshot = sections.Select(CloneSection).ToArray();
        return new AiContextResult(AiContextStatus.Success, snapshot, reasonCode, correlationId);
    }

    public static AiContextResult NoData(Guid? correlationId = null, string reasonCode = "no_data") =>
        Empty(AiContextStatus.NoData, reasonCode, correlationId);

    public static AiContextResult Denied(Guid? correlationId = null, string reasonCode = "access_denied") =>
        Empty(AiContextStatus.Denied, reasonCode, correlationId);

    public static AiContextResult InvalidRequest(Guid? correlationId = null, string reasonCode = "invalid_request") =>
        Empty(AiContextStatus.InvalidRequest, reasonCode, correlationId);

    public static AiContextResult Unavailable(Guid? correlationId = null, string reasonCode = "dependency_unavailable") =>
        Empty(AiContextStatus.Unavailable, reasonCode, correlationId);

    public static AiContextResult Cancelled(Guid? correlationId = null, string reasonCode = "cancelled") =>
        Empty(AiContextStatus.Cancelled, reasonCode, correlationId);

    public static AiContextResult Error(Guid? correlationId = null, string reasonCode = "unexpected_error") =>
        Empty(AiContextStatus.Error, reasonCode, correlationId);

    private static AiContextResult Empty(AiContextStatus status, string reasonCode, Guid? correlationId) =>
        new(status, Array.Empty<AiContextSection>(), reasonCode, correlationId);

    private static AiContextSection CloneSection(AiContextSection section)
    {
        ArgumentNullException.ThrowIfNull(section);
        if (section.Category is null || section.Fields is null || section.Source is null)
            throw new ArgumentException("Une section de succès doit être complète.", nameof(section));

        var fields = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach ((string key, string? value) in section.Fields)
            fields.Add(key, value);

        return section with
        {
            Fields = new ReadOnlyDictionary<string, string?>(fields)
        };
    }

    private static bool IsSafeCode(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length <= 64
        && value[0] is >= 'a' and <= 'z'
        && value.All(static character => character is >= 'a' and <= 'z' or >= '0' and <= '9' or '_');
}

/// <summary>
/// Explicit field allowlist and deterministic item, field-count, and character limits. Excluded
/// fields always override the allowlist. Personal identifiers known to this application are excluded by default.
/// </summary>
public sealed class AiContextPolicy
{
    private static readonly string[] DefaultExcludedFields =
    [
        "Id", "UserId", "OrganizationId", "ClubId", "PlayerId", "AuthorId", "AssignedAdminId",
        "Email", "FullName", "BirthDate", "PhotoPath", "PhotoUpdatedAt", "LogoPath", "LogoUpdatedAt"
    ];

    private readonly HashSet<string> _allowedFields;
    private readonly HashSet<string> _excludedFields;
    private readonly HashSet<AiContextSensitivity> _allowedSensitivities;

    public AiContextPolicy(
        int maxItems,
        int maxFieldCharacters,
        int maxContextCharacters,
        IEnumerable<string> allowedFields,
        IEnumerable<AiContextSensitivity> allowedSensitivities,
        IEnumerable<string>? excludedFields = null,
        AiContextMalformedDataBehavior malformedDataBehavior = AiContextMalformedDataBehavior.RejectContext,
        int maxFieldsPerSection = 32)
    {
        if (maxItems <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxItems));
        if (maxFieldCharacters <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxFieldCharacters));
        if (maxContextCharacters <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxContextCharacters));
        if (maxFieldsPerSection <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxFieldsPerSection));
        ArgumentNullException.ThrowIfNull(allowedFields);
        ArgumentNullException.ThrowIfNull(allowedSensitivities);
        if (!Enum.IsDefined(malformedDataBehavior))
            throw new ArgumentOutOfRangeException(nameof(malformedDataBehavior));

        MaxItems = maxItems;
        MaxFieldCharacters = maxFieldCharacters;
        MaxContextCharacters = maxContextCharacters;
        MaxFieldsPerSection = maxFieldsPerSection;
        MalformedDataBehavior = malformedDataBehavior;
        string[] requestedFields = allowedFields.ToArray();
        if (requestedFields.Any(static value => !IsFieldName(value)))
            throw new ArgumentException("La liste de champs autorisés contient un nom vide ou invalide.", nameof(allowedFields));
        _allowedFields = new HashSet<string>(requestedFields, StringComparer.Ordinal);
        _excludedFields = new HashSet<string>(DefaultExcludedFields, StringComparer.Ordinal);
        if (excludedFields is not null)
            _excludedFields.UnionWith(excludedFields.Where(IsFieldName));
        _allowedSensitivities = new HashSet<AiContextSensitivity>(allowedSensitivities);
        _allowedSensitivities.Remove(AiContextSensitivity.Unclassified);

        if (_allowedSensitivities.Any(static value => !Enum.IsDefined(value)))
            throw new ArgumentException("La politique contient une classification inconnue.", nameof(allowedSensitivities));
    }

    public int MaxItems { get; }
    public int MaxFieldCharacters { get; }
    public int MaxContextCharacters { get; }
    public int MaxFieldsPerSection { get; }
    public AiContextMalformedDataBehavior MalformedDataBehavior { get; }
    public IReadOnlyCollection<string> AllowedFields => Array.AsReadOnly(_allowedFields.ToArray());
    public IReadOnlyCollection<string> ExcludedFields => Array.AsReadOnly(_excludedFields.ToArray());
    public IReadOnlyCollection<AiContextSensitivity> AllowedSensitivities => Array.AsReadOnly(_allowedSensitivities.ToArray());

    internal bool IsFieldAllowed(string name) => _allowedFields.Contains(name) && !_excludedFields.Contains(name);
    internal bool IsSensitivityAllowed(AiContextSensitivity sensitivity) => _allowedSensitivities.Contains(sensitivity);

    private static bool IsFieldName(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.All(static character => char.IsAsciiLetterOrDigit(character) || character == '_');
}
