using Carreer_manager.Domain.Enums;
using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Models;

namespace Carreer_manager.Services.Scouting;

public sealed record WritingAssistResult(bool Success, string Text, string Message);

/// <summary>
/// Aide à la rédaction du scout : reformule et structure uniquement le texte que le scout
/// a lui-même saisi (aucune donnée de la base n'est envoyée au fournisseur IA).
/// </summary>
public sealed class ScoutWritingAssistant
{
    private const int MaxInput = 6000;
    private readonly IAiProvider _provider;
    private readonly ScoutingWorkflowService _workflow;

    public ScoutWritingAssistant(IAiProvider provider, ScoutingWorkflowService workflow)
    {
        _provider = provider ?? throw new ArgumentNullException(nameof(provider));
        _workflow = workflow ?? throw new ArgumentNullException(nameof(workflow));
    }

    public async Task<WritingAssistResult> ImproveAsync(string section, string draft, CancellationToken ct = default)
    {
        var actor = _workflow.CurrentActor();
        if (actor is null || actor.Role != UserRole.Scout)
            return new(false, draft, "Réservé aux scouts connectés.");
        if (string.IsNullOrWhiteSpace(draft))
            return new(false, draft, "Rédigez d'abord quelques lignes : l'IA améliore votre texte, elle n'invente pas l'analyse.");
        string input = draft.Trim();
        if (input.Length > MaxInput) input = input[..MaxInput];

        var request = new AiChatRequest(new[]
        {
            new AiChatMessage(AiMessageRole.System,
                "Tu es un assistant de rédaction pour un scout de football professionnel. " +
                "Réécris le texte fourni en français clair, structuré et professionnel. " +
                "Conserve strictement les faits, chiffres et jugements du scout ; n'ajoute aucune information, statistique ou nom absent du texte. " +
                "Réponds uniquement avec le texte amélioré, sans préambule."),
            new AiChatMessage(AiMessageRole.User, $"Section : {section}\n\nTexte du scout :\n{input}")
        }, maxTokens: 900);

        try
        {
            var response = await _provider.SendAsync(request, ct);
            string text = response.Content?.Trim() ?? string.Empty;
            return text.Length == 0
                ? new(false, draft, "L'IA n'a renvoyé aucun texte.")
                : new(true, text, "Proposition de l'IA : relisez-la avant d'enregistrer.");
        }
        catch (AiProviderException)
        {
            return new(false, draft, "Service IA indisponible : vérifiez OPENROUTER_API_KEY et la connexion réseau.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or ArgumentException or InvalidOperationException)
        {
            return new(false, draft, "Service IA indisponible pour le moment.");
        }
    }
}
