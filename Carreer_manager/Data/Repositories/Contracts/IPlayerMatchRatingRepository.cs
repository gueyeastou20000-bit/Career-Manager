using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

/// <summary>
/// Accès aux évaluations subjectives. Les évaluations sont immuables :
/// aucune méthode de modification ou de suppression n'est exposée,
/// afin de conserver l'historique complet.
/// </summary>
public interface IPlayerMatchRatingRepository
{
    PlayerMatchRating? GetById(Guid id);

    /// <summary>Évaluations d'un match, triées par date d'évaluation.</summary>
    IReadOnlyList<PlayerMatchRating> GetByMatchId(Guid matchId);

    /// <summary>Évaluations d'un joueur, triées par date d'évaluation.</summary>
    IReadOnlyList<PlayerMatchRating> GetByPlayerId(Guid playerId);

    void Add(PlayerMatchRating rating);
}
