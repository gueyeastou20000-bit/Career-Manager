using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.Contracts;

/// <summary>
/// Lecture seule des compétitions et clubs nécessaires au module matchs
/// (noms, logos, listes de filtres). Ces données appartiennent à d'autres modules :
/// ce contrat est volontairement minimal et ne permet aucune écriture.
/// L'implémentation SQLite actuelle est provisoire et devra être remplacée par
/// un adaptateur au-dessus des repositories officiels des ligues et clubs
/// dès qu'ils seront publiés.
/// </summary>
public interface IMatchReferenceDataReader
{
    IReadOnlyList<CompetitionReference> GetCompetitions();

    CompetitionReference? GetCompetition(Guid id);

    IReadOnlyList<ClubReference> GetClubs();

    ClubReference? GetClub(Guid id);
}
