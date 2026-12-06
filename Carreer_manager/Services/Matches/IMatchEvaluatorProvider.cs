using Carreer_manager.Enums;

namespace Carreer_manager.Services.Matches;

/// <summary>Utilisateur authentifié qui réalise une évaluation.</summary>
public sealed record MatchEvaluator(Guid UserId, UserRole Role, string DisplayName);

/// <summary>
/// Point d'intégration avec le module d'authentification (hors périmètre du module matchs).
/// L'auteur d'une évaluation est toujours fourni par ce contrat, jamais par l'interface :
/// un rôle choisi librement dans l'écran n'est pas une preuve d'identité.
/// </summary>
public interface IMatchEvaluatorProvider
{
    /// <summary>Évaluateur courant, ou null si aucun utilisateur authentifié n'est disponible.</summary>
    MatchEvaluator? GetCurrentEvaluator();
}

/// <summary>
/// Implémentation par défaut tant que l'authentification n'est pas intégrée :
/// aucune identité, donc aucune évaluation ne peut être créée (consultation possible).
/// </summary>
public sealed class UnavailableMatchEvaluatorProvider : IMatchEvaluatorProvider
{
    public MatchEvaluator? GetCurrentEvaluator() => null;
}
