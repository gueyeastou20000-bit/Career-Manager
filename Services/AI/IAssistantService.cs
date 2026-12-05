namespace Carreer_manager.Services.AI;

public interface IAssistantService
{
    Task<AssistantResponse> AskAsync(
        string prompt,
        AssistantContext context,
        CancellationToken cancellationToken = default);
}
