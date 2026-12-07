using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Context;

/// <summary>
/// Retrieves only resources selected by the validated request. Implementations must not expose
/// an unbounded GetAll operation and must apply any available scope filters before returning data.
/// </summary>
public interface IAiContextDataProvider
{
    Task<IReadOnlyList<AiContextSection?>> GetTargetedSectionsAsync(
        AiContextRequest request,
        UserIdentity trustedIdentity,
        CancellationToken cancellationToken = default);
}

/// <summary>Signals that a required technical dependency is unavailable, not that access was denied.</summary>
public sealed class AiContextDependencyUnavailableException : Exception
{
    public AiContextDependencyUnavailableException() : base("A required context dependency is unavailable.") { }
}
