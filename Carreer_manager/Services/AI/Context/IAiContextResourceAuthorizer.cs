using Carreer_manager.Services.AI.Authorization;

namespace Carreer_manager.Services.AI.Context;

public enum AiContextResourceAccess
{
    Allowed,
    Denied,
    Unverifiable
}

public sealed record AiContextResourceDecision(AiContextResourceAccess Access)
{
    public static AiContextResourceDecision Allow { get; } = new(AiContextResourceAccess.Allowed);
    public static AiContextResourceDecision Deny { get; } = new(AiContextResourceAccess.Denied);
    public static AiContextResourceDecision CannotVerify { get; } = new(AiContextResourceAccess.Unverifiable);
}

/// <summary>
/// Verifies the descriptor and every requested resource identifier separately from capability
/// authorization. Allowed is valid only when all identifiers are individually in scope. Unknown
/// ownership must return Unverifiable; it must never be treated as global access. An empty
/// descriptor must not receive Allowed; the verifier should deny or mark it unverifiable.
/// </summary>
public interface IAiContextResourceAuthorizer
{
    Task<AiContextResourceDecision> CheckAsync(
        UserIdentity trustedIdentity,
        AiResourceDescriptor resource,
        IReadOnlyList<Guid> resourceIds,
        CancellationToken cancellationToken = default);
}
