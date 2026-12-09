using System.Text.RegularExpressions;

namespace Carreer_manager.Services.AI.Configuration;

/// <summary>Modèle proposé dans l'interface (tous accessibles avec une seule clé OpenRouter).</summary>
public sealed record AiModelChoice(string Id, string Label, string Vendor, string Description);

/// <summary>
/// Catalogue des modèles IA sélectionnables. OpenRouter donne accès à Claude, GPT, Gemini,
/// Mistral, DeepSeek… derrière la même API : changer de fournisseur revient à changer d'identifiant.
/// </summary>
public static partial class AiModelCatalog
{
    /// <summary>
    /// Choix proposés, vérifiés sur https://openrouter.ai/api/v1/models (décembre 2026).
    /// Les modèles « :free » fonctionnent avec une clé OpenRouter gratuite, sans crédit
    /// (quotas limités : quelques dizaines de requêtes par jour).
    /// </summary>
    public static IReadOnlyList<AiModelChoice> Recommended { get; } = new AiModelChoice[]
    {
        new("google/gemma-4-31b-it:free", "Gemma 4 31B — gratuit", "Google", "Gratuit, bon en français (par défaut)."),
        new("nvidia/nemotron-3-ultra-550b-a55b:free", "Nemotron 3 Ultra — gratuit", "NVIDIA", "Gratuit, très grand modèle, plus lent."),
        new("meta/muse-ember-1.1:free", "Muse Ember 1.1 — gratuit", "Meta", "Gratuit."),
        new("nvidia/nemotron-3.5-super-vl:free", "Nemotron 3.5 Super — gratuit", "NVIDIA", "Gratuit."),
        new("google/gemma-4-26b-a4b-it:free", "Gemma 4 26B — gratuit", "Google", "Gratuit et rapide."),
        new("google/gemini-3.1-flash-lite", "Gemini 3.1 Flash Lite", "Google", "Payant, rapide et économique."),
        new("anthropic/claude-sonnet-5.5", "Claude Sonnet 5.5", "Anthropic", "Payant : analyses détaillées et rédaction de rapports."),
        new("anthropic/claude-haiku-5.5", "Claude Haiku 5.5", "Anthropic", "Payant : réponses rapides à faible coût."),
        new("openai/gpt-6.2-sol", "GPT-6.2 Sol", "OpenAI", "Payant : modèle généraliste d'OpenAI."),
        new("mistralai/mistral-large-4-0", "Mistral Large 4", "Mistral AI", "Payant : modèle européen, très bon en français.")
    };

    /// <summary>Modèle utilisé tant que l'utilisateur n'en a pas choisi : gratuit.</summary>
    public static string DefaultModelId => Recommended[0].Id;

    /// <summary>Ordre de bascule automatique quand un modèle gratuit est saturé.</summary>
    public static IReadOnlyList<string> FreeFallbackIds { get; } =
        Recommended.Where(m => IsFree(m.Id)).Select(m => m.Id).ToArray();

    public static bool IsFree(string? modelId) =>
        modelId is not null && modelId.EndsWith(":free", StringComparison.OrdinalIgnoreCase);

    /// <summary>Identifiant OpenRouter « fournisseur/modèle », sans espace ni caractère d'URL.</summary>
    public static bool IsValidModelId(string? modelId) =>
        !string.IsNullOrWhiteSpace(modelId)
        && modelId.Length <= 128
        && ModelIdPattern().IsMatch(modelId.Trim());

    public static string Describe(string? modelId)
    {
        if (string.IsNullOrWhiteSpace(modelId)) return "Modèle par défaut";
        AiModelChoice? known = Recommended.FirstOrDefault(m => string.Equals(m.Id, modelId, StringComparison.OrdinalIgnoreCase));
        return known is null ? modelId : $"{known.Label} ({known.Vendor})";
    }

    [GeneratedRegex(@"^~?[a-z0-9][a-z0-9._-]*/[a-z0-9][a-z0-9._:-]*$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex ModelIdPattern();
}
