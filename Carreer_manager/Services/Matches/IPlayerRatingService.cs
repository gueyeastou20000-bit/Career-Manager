using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Interface publique d'évaluation subjective des joueurs après un match.
/// Les évaluations sont conservées intégralement (aucune suppression, révisions chaînées)
/// et restent séparées des statistiques objectives.
/// </summary>
public interface IPlayerRatingService
{
    /// <summary>Description de la méthode de calcul de la note globale.</summary>
    string OverallMethodDescription { get; }

    /// <summary>Évaluateur courant (null si aucun utilisateur authentifié).</summary>
    MatchEvaluator? CurrentEvaluator { get; }

    /// <summary>Note globale selon la méthode par défaut (aperçu dans les écrans de saisie).</summary>
    double PreviewOverall(double technical, double tactical, double physical, double mental, double collective);

    /// <summary>
    /// Enregistre une nouvelle évaluation. Auteur, rôle et date sont fixés par le service
    /// à partir de l'évaluateur authentifié ; les valeurs fournies sont ignorées.
    /// </summary>
    PlayerMatchRating Rate(PlayerMatchRating draft);

    /// <summary>Crée une révision d'une évaluation existante du même auteur (l'originale est conservée).</summary>
    PlayerMatchRating Revise(Guid previousRatingId, PlayerMatchRating draft);

    /// <summary>Toutes les évaluations du match, y compris remplacées, par date.</summary>
    IReadOnlyList<PlayerRatingView> GetMatchRatings(Guid matchId);

    /// <summary>Moyennes des évaluations actuelles par joueur pour le match.</summary>
    IReadOnlyList<PlayerRatingSummary> GetMatchSummary(Guid matchId);

    /// <summary>Historique complet des évaluations d'un joueur, par date.</summary>
    IReadOnlyList<PlayerRatingView> GetPlayerHistory(Guid playerId);
}
