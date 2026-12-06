using Carreer_manager.Services.AI.Admin.Contracts;
using Carreer_manager.Services.AI.Admin.Models;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Context;

namespace Carreer_manager.Services.AI.Admin.Services;

/// <summary>
/// Adaptateur entre <see cref="IAdminAuditDataProvider"/> et <see cref="IAiContextDataProvider"/>
/// afin que toute synthèse IA passe obligatoirement par <see cref="AiContextEngine"/>.
/// </summary>
public sealed class AdminAuditContextDataProvider : IAiContextDataProvider
{
    private readonly IAdminAuditDataProvider _auditDataProvider;

    public AdminAuditContextDataProvider(IAdminAuditDataProvider auditDataProvider)
    {
        _auditDataProvider = auditDataProvider ?? throw new ArgumentNullException(nameof(auditDataProvider));
    }

    public async Task<IReadOnlyList<AiContextSection?>> GetTargetedSectionsAsync(
        AiContextRequest request,
        UserIdentity trustedIdentity,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(trustedIdentity);
        cancellationToken.ThrowIfCancellationRequested();

        if (!TryMapAuditType(request.Permission, out AdminAuditType auditType))
            return Array.Empty<AiContextSection?>();

        int pageSize = request.MaxItems is > 0 and <= AdminPagination.MaxPageSize
            ? request.MaxItems.Value
            : 20;

        var adminRequest = new AdminAuditRequest(
            AuditType: auditType,
            Context: new AdminAuditContext(
                RequesterId: trustedIdentity.UserId,
                ClaimedRole: null,
                OrganizationId: request.Resource?.OrganizationId,
                ClubId: request.Resource?.ClubId,
                CorrelationId: request.CorrelationId,
                RequestedAt: DateTimeOffset.UtcNow),
            TargetResourceIds: request.ResourceIds,
            Filter: new AdminAuditFilter(ResourceType: request.Resource?.ResourceType),
            Pagination: new AdminPagination(PageSize: pageSize, Offset: 0),
            Prompt: request.Query);

        AdminDataAccessResult dataResult = await _auditDataProvider
            .GetAuthorizedRecordsAsync(adminRequest, trustedIdentity, cancellationToken)
            .ConfigureAwait(false);

        if (dataResult.Status == AdminDataAccessStatus.Unavailable)
            throw new AiContextDependencyUnavailableException();

        if (dataResult.Status != AdminDataAccessStatus.Success || dataResult.Records.Count == 0)
            return Array.Empty<AiContextSection?>();

        var sections = new List<AiContextSection?>(dataResult.Records.Count);
        foreach (AdminAuditRecord record in dataResult.Records)
        {
            cancellationToken.ThrowIfCancellationRequested();
            sections.Add(new AiContextSection(
                Category: string.IsNullOrWhiteSpace(record.ResourceType) ? "admin_record" : record.ResourceType,
                Fields: record.Fields,
                Source: new AiContextSource(record.ResourceType, record.ResourceId, record.SourceTimestamp),
                Sensitivity: AiContextSensitivity.Internal));
        }

        return sections;
    }

    private static bool TryMapAuditType(AiPermission permission, out AdminAuditType auditType)
    {
        switch (permission)
        {
            case AiPermission.DetectDataAnomalies:
                auditType = AdminAuditType.AnomalyDetection;
                return true;
            case AiPermission.ProposeDuplicateMerges:
                auditType = AdminAuditType.DuplicateAssessment;
                return true;
            case AiPermission.ReadAuditLogSummaries:
                auditType = AdminAuditType.AccessLogSummary;
                return true;
            default:
                auditType = default;
                return false;
        }
    }
}
