using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Interface publique de gestion des matchs, utilisable par les autres modules.
/// Toutes les écritures sont validées avant enregistrement
/// (<see cref="MatchValidationException"/> en cas d'incohérence).
/// </summary>
public interface IMatchService
{
    IReadOnlyList<MatchOverview> Search(MatchSearchCriteria criteria);

    MatchOverview? GetOverview(Guid matchId);

    Match? GetById(Guid matchId);

    IReadOnlyList<CompetitionReference> GetCompetitions();

    IReadOnlyList<ClubReference> GetClubs();

    IReadOnlyList<string> GetSeasons();

    Match Create(Match match);

    void Update(Match match);

    /// <summary>
    /// Change l'état du match en respectant les transitions autorisées
    /// (ex. un match terminé ou annulé ne revient pas en arrière).
    /// </summary>
    void ChangeStatus(Guid matchId, MatchStatus status, int? homeScore = null, int? awayScore = null);

    /// <summary>Supprime un match sans évaluation ; refusé sinon.</summary>
    void Delete(Guid matchId);
}
