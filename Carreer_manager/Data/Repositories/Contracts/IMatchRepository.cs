using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

/// <summary>
/// Accès aux matchs et à leurs statistiques collectives (module Match &amp; Performance).
/// </summary>
public interface IMatchRepository
{
    Match? GetById(Guid id);

    /// <summary>Matchs correspondant aux filtres, triés par date de coup d'envoi décroissante.</summary>
    IReadOnlyList<Match> Search(MatchSearchCriteria criteria);

    /// <summary>Saisons distinctes présentes, de la plus récente à la plus ancienne.</summary>
    IReadOnlyList<string> GetSeasons();

    void Add(Match match);

    void Update(Match match);

    /// <summary>
    /// Supprime un match et, en cascade, ses événements, statistiques et performances.
    /// Refusé par SQLite si des évaluations y sont rattachées (historique protégé).
    /// </summary>
    bool Delete(Guid id);

    IReadOnlyList<MatchTeamStats> GetTeamStats(Guid matchId);

    /// <summary>Crée ou remplace les statistiques d'une équipe (unicité match + côté).</summary>
    void UpsertTeamStats(MatchTeamStats stats);
}
