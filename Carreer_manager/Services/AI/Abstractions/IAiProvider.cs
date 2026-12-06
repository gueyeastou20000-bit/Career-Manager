using Carreer_manager.Services.AI.Models;

namespace Carreer_manager.Services.AI.Abstractions;

/// <summary>Contrat commun pour une génération conversationnelle non diffusée en continu.</summary>
public interface IAiProvider
{
    Task<AiChatResponse> SendAsync(
        AiChatRequest request,
        CancellationToken cancellationToken = default);
}
