using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Development;

public sealed record PremierLeagueDemoSeedReport(
    bool LeagueCreated,
    bool CompetitionCreated,
    int ClubsCreated,
    int ClubCompetitionLinksCreated,
    int PlayersCreated,
    int PlayersPreserved,
    IReadOnlyList<string> PreservedPlayerClubDifferences);

/// <summary>Creates only missing demo data, atomically; existing records are never updated or deleted.</summary>
public sealed class PremierLeagueDemoSeedRunner
{
    public const string Season = "2026/2027";
    public const string LeagueName = "Premier League";
    private readonly DatabaseConnectionFactory _factory;
    private readonly ILeagueRepository _leagues;
    private readonly IClubRepository _clubs;
    private readonly ICompetitionRepository _competitions;
    private readonly IPlayerRepository _players;

    private static readonly (string Name, string Position, string Club, string Photo)[] DemoPlayers =
    [
        ("Lucas Bernard", "Attaquant", "Chelsea", "lucas_bernard.jpg"),
        ("Thomas Moreau", "Milieu offensif", "Liverpool", "thomas_moreau.jpg"),
        ("Hugo Lefèvre", "Gardien", "Manchester City", "hugo_lefevre.jpg"),
        ("Emma Dubois", "Défenseur", "Arsenal", "emma_dubois.jpg"),
        ("Malik Petit", "Milieu défensif", "Newcastle United", "malik_petit.jpg"),
        ("Antoine Martin", "Défenseur", "Aston Villa", "antoine_martin.jpg"),
        ("Kévin Dubois", "Milieu offensif", "Manchester United", "kevin_dubois.jpg"),
        ("Léo Garcia", "Attaquant", "Tottenham Hotspur", "leo_garcia.jpg")
    ];

    private static readonly string[] DemoClubs =
    [
        "AFC Bournemouth", "Arsenal", "Aston Villa", "Brentford", "Brighton & Hove Albion",
        "Chelsea", "Coventry City", "Crystal Palace", "Everton", "Fulham", "Hull City",
        "Ipswich Town", "Leeds United", "Liverpool", "Manchester City", "Manchester United",
        "Newcastle United", "Nottingham Forest", "Sunderland", "Tottenham Hotspur"
    ];

    public PremierLeagueDemoSeedRunner(DatabaseConnectionFactory factory, ILeagueRepository leagues,
        IClubRepository clubs, ICompetitionRepository competitions, IPlayerRepository players)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _leagues = leagues ?? throw new ArgumentNullException(nameof(leagues));
        _clubs = clubs ?? throw new ArgumentNullException(nameof(clubs));
        _competitions = competitions ?? throw new ArgumentNullException(nameof(competitions));
        _players = players ?? throw new ArgumentNullException(nameof(players));
    }

    public PremierLeagueDemoSeedReport Run(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        string root = Path.GetFullPath(repositoryRoot);
        string? missing = DemoPlayers
            .Select(p => Path.Combine(root, "Media", "Players", "Photos", p.Photo))
            .FirstOrDefault(path => !File.Exists(path));
        if (missing is not null)
            throw new FileNotFoundException("Le seed est arrêté avant toute écriture : un portrait requis est absent.", missing);

        using SqliteConnection connection = _factory.CreateOpenConnection();
        using SqliteTransaction transaction = connection.BeginTransaction();
        try
        {
            PremierLeagueDemoSeedReport report = RunInTransaction(transaction);
            transaction.Commit();
            return report;
        }
        catch (Exception seedError)
        {
            try
            {
                transaction.Rollback();
            }
            catch (Exception rollbackError)
            {
                throw new AggregateException("Le seed a échoué et le rollback SQLite a également échoué.", seedError, rollbackError);
            }

            throw;
        }
    }

    private PremierLeagueDemoSeedReport RunInTransaction(SqliteTransaction transaction)
    {
        League? league = _leagues.FindByName(LeagueName, transaction);
        bool leagueCreated = league is null;
        if (league is null)
        {
            league = new League { Name = LeagueName, Country = "England", Tier = 1 };
            _leagues.Add(league, transaction);
        }

        Competition? competition = _competitions.FindByNameAndSeason(LeagueName, Season, transaction);
        bool competitionCreated = competition is null;
        if (competition is null)
        {
            competition = new Competition
            {
                LeagueId = league.Id, Name = LeagueName, Season = Season,
                Type = 0, Country = "England", IsActive = true
            };
            _competitions.Add(competition, transaction);
        }

        int clubsCreated = 0;
        var clubsByName = new Dictionary<string, Club>(StringComparer.OrdinalIgnoreCase);
        foreach (string name in DemoClubs)
        {
            Club? club = _clubs.FindByName(name, transaction);
            if (club is null)
            {
                club = new Club { LeagueId = league.Id, Name = name, Country = "England", City = string.Empty };
                _clubs.Add(club, transaction);
                clubsCreated++;
            }
            clubsByName.Add(name, club);
        }

        int linksCreated = 0;
        foreach (Club club in clubsByName.Values)
            if (_competitions.AddClub(competition.Id, club.Id, transaction)) linksCreated++;

        int playersCreated = 0;
        int playersPreserved = 0;
        var differences = new List<string>();
        IReadOnlyList<Player> currentPlayers = _players.GetAll(transaction);
        foreach (var definition in DemoPlayers)
        {
            Player[] matches = currentPlayers.Where(player =>
                string.Equals(player.FullName.Trim(), definition.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (matches.Length > 1)
                throw new InvalidDataException($"Plusieurs joueurs portent le nom « {definition.Name} »; le seed s'arrête sans les modifier.");

            Club club = clubsByName[definition.Club];
            if (matches.Length == 1)
            {
                playersPreserved++;
                if (matches[0].ClubId != club.Id)
                    differences.Add($"{definition.Name}: club conservé (différent de {definition.Club}).");
                continue;
            }

            string relativePhoto = Path.Combine("Media", "Players", "Photos", definition.Photo)
                .Replace(Path.DirectorySeparatorChar, '/');
            _players.Add(new Player
            {
                ClubId = club.Id,
                FullName = definition.Name,
                // DateOnly.MinValue is the existing unknown-date sentinel, not an invented birth date.
                BirthDate = DateOnly.MinValue,
                PrimaryPosition = definition.Position,
                CurrentClub = club.Name,
                PhotoPath = relativePhoto,
                Status = ValidationStatus.PendingVerification
            }, transaction);
            playersCreated++;
        }

        return new PremierLeagueDemoSeedReport(leagueCreated, competitionCreated, clubsCreated,
            linksCreated, playersCreated, playersPreserved, differences);
    }
}
