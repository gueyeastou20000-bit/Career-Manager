using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;

namespace Carreer_manager.Services.ReferenceData;

/// <summary>Application-facing read service for reference data; pages never open SQLite directly.</summary>
public sealed class ReferenceDataService
{
    private readonly ILeagueRepository _leagues;
    private readonly IClubRepository _clubs;
    private readonly ICompetitionRepository _competitions;

    public ReferenceDataService(ILeagueRepository leagues, IClubRepository clubs, ICompetitionRepository competitions)
    {
        _leagues = leagues ?? throw new ArgumentNullException(nameof(leagues));
        _clubs = clubs ?? throw new ArgumentNullException(nameof(clubs));
        _competitions = competitions ?? throw new ArgumentNullException(nameof(competitions));
    }

    public IReadOnlyList<League> GetLeagues() => _leagues.GetAll();
    public League? GetLeague(Guid id) => _leagues.GetById(id);
    public IReadOnlyList<Club> GetClubs() => _clubs.GetAll();
    public IReadOnlyList<Club> GetClubs(Guid leagueId) => _clubs.GetByLeagueId(leagueId);
    public Club? GetClub(Guid id) => _clubs.GetById(id);
    public IReadOnlyList<Competition> GetCompetitions() => _competitions.GetAll();
    public Competition? GetCompetition(Guid id) => _competitions.GetById(id);
    public IReadOnlyList<Guid> GetCompetitionClubIds(Guid competitionId) => _competitions.GetClubIds(competitionId);
}
