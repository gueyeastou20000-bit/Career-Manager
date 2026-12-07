using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Context;

/// <summary>
/// Fail-closed orchestration foundation. It does not access persistence, call an AI provider,
/// or claim organization isolation; concrete resource authorization must prove the requested scope.
/// </summary>
public sealed class AiContextEngine : IAiContextEngine
{
    private readonly ICurrentIdentityProvider _identityProvider;
    private readonly AiAuthorizationService _authorizationService;
    private readonly IAiContextResourceAuthorizer _resourceAuthorizer;
    private readonly IAiContextDataProvider _dataProvider;
    private readonly AiContextPolicy _policy;

    public AiContextEngine(
        ICurrentIdentityProvider identityProvider,
        AiAuthorizationService authorizationService,
        IAiContextResourceAuthorizer resourceAuthorizer,
        IAiContextDataProvider dataProvider,
        AiContextPolicy policy)
    {
        _identityProvider = identityProvider ?? throw new ArgumentNullException(nameof(identityProvider));
        _authorizationService = authorizationService ?? throw new ArgumentNullException(nameof(authorizationService));
        _resourceAuthorizer = resourceAuthorizer ?? throw new ArgumentNullException(nameof(resourceAuthorizer));
        _dataProvider = dataProvider ?? throw new ArgumentNullException(nameof(dataProvider));
        _policy = policy ?? throw new ArgumentNullException(nameof(policy));
    }

    public async Task<AiContextResult> BuildAsync(AiContextRequest? request, CancellationToken cancellationToken = default)
    {
        Guid? correlationId = request?.CorrelationId;
        if (correlationId == Guid.Empty)
            correlationId = null;
        if (request is null)
            return AiContextResult.InvalidRequest(correlationId);

        try
        {
            request = request with
            {
                ResourceIds = request.ResourceIds is null
                    ? null
                    : Array.AsReadOnly(request.ResourceIds.ToArray())
            };
            if (!IsValidRequest(request))
                return AiContextResult.InvalidRequest(correlationId);
            cancellationToken.ThrowIfCancellationRequested();
            UserIdentity? identity = await _identityProvider.GetCurrentIdentityAsync(cancellationToken).ConfigureAwait(false);
            if (identity is null || !identity.IsAuthenticated || !identity.IsActive || identity.UserId == Guid.Empty || !Enum.IsDefined(identity.Role))
                return AiContextResult.Denied(correlationId);

            // Authorize exactly the resolved trusted snapshot; do not trust request/UI role claims.
            AuthorizationDecision capability = _authorizationService.AuthorizeIdentity(identity, request!.Permission);
            if (!capability.IsAllowed)
                return AiContextResult.Denied(correlationId);

            cancellationToken.ThrowIfCancellationRequested();
            AiContextResourceDecision resourceDecision = await _resourceAuthorizer
                .CheckAsync(identity, request.Resource!, request.ResourceIds ?? Array.Empty<Guid>(), cancellationToken).ConfigureAwait(false);
            if (resourceDecision.Access == AiContextResourceAccess.Denied)
                return AiContextResult.Denied(correlationId, "resource_denied");
            if (resourceDecision.Access != AiContextResourceAccess.Allowed)
                return AiContextResult.Unavailable(correlationId, "scope_unverifiable");

            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<AiContextSection?> candidates = await _dataProvider
                .GetTargetedSectionsAsync(request, identity, cancellationToken).ConfigureAwait(false);
            if (candidates is null)
                return AiContextResult.Error(correlationId, "invalid_provider_result");
            if (candidates.Count == 0)
                return AiContextResult.NoData(correlationId);
            if (candidates.Count > _policy.MaxItems)
                return AiContextResult.InvalidRequest(correlationId, "context_limit_exceeded");

            List<AiContextSection> safeSections = new();
            int totalCharacters = 0;
            foreach (AiContextSection? candidate in candidates)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (candidate is null || string.IsNullOrWhiteSpace(candidate.Category)
                    || candidate.Category.Length > _policy.MaxFieldCharacters
                    || candidate.Fields is null || candidate.Source is null
                    || !Enum.IsDefined(candidate.Sensitivity))
                {
                    if (_policy.MalformedDataBehavior == AiContextMalformedDataBehavior.RejectContext)
                        return AiContextResult.Error(correlationId, "malformed_data");
                    continue;
                }
                if (!_policy.IsSensitivityAllowed(candidate.Sensitivity))
                    continue;
                int sourceFieldCount = candidate.Fields.Count;
                if (sourceFieldCount > _policy.MaxFieldsPerSection
                    && _policy.MalformedDataBehavior == AiContextMalformedDataBehavior.RejectContext)
                    return AiContextResult.Error(correlationId, "field_limit_exceeded");

                Dictionary<string, string?> fields = new(
                    Math.Min(sourceFieldCount, _policy.MaxFieldsPerSection),
                    StringComparer.Ordinal);
                long sectionCharacters = candidate.Category.Length;
                bool discardSection = false;
                int examinedFields = 0;
                foreach ((string name, string? value) in candidate.Fields)
                {
                    if (examinedFields++ >= _policy.MaxFieldsPerSection)
                        break;
                    if (name is null || !_policy.IsFieldAllowed(name))
                        continue;
                    if (value is not null && value.Length > _policy.MaxFieldCharacters)
                    {
                        if (_policy.MalformedDataBehavior == AiContextMalformedDataBehavior.RejectContext)
                            return AiContextResult.Error(correlationId, "malformed_data");
                        continue;
                    }
                    long fieldCharacters = (long)name.Length + (value?.Length ?? 0);
                    long proposedSectionCharacters = sectionCharacters + fieldCharacters;
                    long proposedTotalCharacters = totalCharacters + proposedSectionCharacters;
                    if (proposedTotalCharacters > _policy.MaxContextCharacters)
                    {
                        if (_policy.MalformedDataBehavior == AiContextMalformedDataBehavior.RejectContext)
                            return AiContextResult.InvalidRequest(correlationId, "context_limit_exceeded");
                        discardSection = true;
                        break;
                    }

                    // The per-section field count and global character budget are checked before insertion.
                    fields.Add(name, value);
                    sectionCharacters = proposedSectionCharacters;
                }
                if (discardSection || fields.Count == 0)
                    continue;

                safeSections.Add(new AiContextSection(candidate.Category, fields, candidate.Source, candidate.Sensitivity));
                totalCharacters += (int)sectionCharacters;
            }

            return safeSections.Count == 0
                ? AiContextResult.NoData(correlationId, "no_usable_data")
                : AiContextResult.Success(safeSections, correlationId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return AiContextResult.Cancelled(correlationId);
        }
        catch (AiContextDependencyUnavailableException)
        {
            return AiContextResult.Unavailable(correlationId);
        }
        catch (Exception)
        {
            // Do not return exception messages, types, stack traces, or raw provider data.
            return AiContextResult.Error(correlationId);
        }
    }

    private bool IsValidRequest(AiContextRequest? request) =>
        request is not null
        && Enum.IsDefined(request.Permission)
        && request.Resource is not null
        && (request.Resource.OrganizationId is null || request.Resource.OrganizationId != Guid.Empty)
        && (request.Resource.ClubId is null || request.Resource.ClubId != Guid.Empty)
        && (request.Resource.PlayerId is null || request.Resource.PlayerId != Guid.Empty)
        && (request.Resource.ResourceId is null || request.Resource.ResourceId != Guid.Empty)
        && (request.ResourceIds is null || (request.ResourceIds.Count > 0 && request.ResourceIds.Count <= _policy.MaxItems && request.ResourceIds.All(static id => id != Guid.Empty)))
        && (request.Query is null || request.Query.Length <= 512)
        && (request.MaxItems is null || (request.MaxItems.Value > 0 && request.MaxItems.Value <= _policy.MaxItems))
        && IsValidSearchFilter(request.SearchFilter)
        && request.CorrelationId != Guid.Empty;

    private static bool IsValidSearchFilter(AiPlayerSearchFilter? filter) =>
        filter is null
        || ((filter.NameContains is null || filter.NameContains.Length <= 100)
            && (filter.ClubId is null || filter.ClubId != Guid.Empty)
            && (filter.PrimaryPosition is null || filter.PrimaryPosition.Length <= 64)
            && (filter.Status is null || Enum.IsDefined(filter.Status.Value)));
}
