using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.AI;

public sealed class ClientScoutAssistant : IAssistantService
{
    public Task<AssistantResponse> AskAsync(
        string prompt,
        AssistantContext context,
        CancellationToken cancellationToken = default)
    {
        if (context.RequesterRole == UserRole.Player)
        {
            return Task.FromResult(new AssistantResponse(
                Summary: "Accès refusé : l'assistant scouting est réservé aux profils d'analyse et de recrutement.",
                Sources: Array.Empty<string>(),
                RequiresHumanApproval: false
            ));
        }

        return Task.FromResult(new AssistantResponse(
            Summary: $"[Brouillon analyse] Requête reçue : \"{prompt}\". Connectez le fournisseur LLM/données pour générer la réponse contextualisée.",
            Sources: new[] { "Players", "PlayerSeasonStats", "ScoutingReports" },
            RequiresHumanApproval: false
        ));
    }

    public Task<IReadOnlyList<Player>> SearchPlayersNaturalLanguageAsync(
        string query,
        AssistantContext context,
        CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Player>>(Array.Empty<Player>());

    public Task<string> SummarizeReportsAsync(
        Guid playerId,
        AssistantContext context,
        CancellationToken cancellationToken = default)
        => Task.FromResult($"Synthèse des rapports à venir pour le joueur {playerId}.");

    public Task<PlayerComparisonResult> ComparePlayersAsync(
        IReadOnlyList<Guid> playerIds,
        AssistantContext context,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new PlayerComparisonResult(
            PlayerIds: playerIds,
            ComparisonSummary: "Comparaison à initialiser avec les statistiques par 90 minutes.",
            Highlights: Array.Empty<string>()
        ));
}
