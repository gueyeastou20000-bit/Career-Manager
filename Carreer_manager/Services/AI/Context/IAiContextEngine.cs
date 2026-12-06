namespace Carreer_manager.Services.AI.Context;

public interface IAiContextEngine
{
    Task<AiContextResult> BuildAsync(
        AiContextRequest? request,
        CancellationToken cancellationToken = default);
}
