using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.RepositoryTests;

/// <summary>
/// Base SQLite temporaire et données de référence pour les tests du module matchs.
/// Les ligues, clubs et utilisateurs sont insérés directement car leurs modules
/// n'exposent pas encore de repository ; les joueurs passent par IPlayerRepository.
/// </summary>
internal sealed class MatchTestFixture : IDisposable
{
    private readonly string _path = Path.Combine(
        Path.GetTempPath(), $"cm_match_tests_{Guid.NewGuid():N}.db");

    public MatchTestFixture()
    {
        var database = new DatabaseInitializer(_path);
        database.Initialize();
        Factory = new DatabaseConnectionFactory(database.ConnectionString);

        Players = new SqlitePlayerRepository(Factory);
        Matches = new SqliteMatchRepository(Factory);
        Events = new SqliteMatchEventRepository(Factory);
        Performances = new SqliteMatchPerformanceRepository(Factory);
        PitchEvents = new SqlitePitchEventRepository(Factory);
        Ratings = new SqlitePlayerMatchRatingRepository(Factory);
        SeasonStats = new SqlitePlayerSeasonStatRepository(Factory);
        References = new SqliteMatchReferenceDataReader(Factory);

        Execute("INSERT INTO Leagues (Id, Name, Country) VALUES ($a, 'Ligue Test', 'FR');", ("$a", LeagueId));
        Execute("INSERT INTO Clubs (Id, LeagueId, Name) VALUES ($a, $b, 'FC Domicile');", ("$a", HomeClubId), ("$b", LeagueId));
        Execute("INSERT INTO Clubs (Id, LeagueId, Name) VALUES ($a, $b, 'AS Extérieur');", ("$a", AwayClubId), ("$b", LeagueId));
        Execute("INSERT INTO Users (Id, FullName, Email, Role) VALUES ($a, 'Analyste Test', $b, 1);",
            ("$a", AnalystId), ("$b", $"analyst_{AnalystId:N}@test.local"));

        foreach (string season in new[] { "2024/2025", "2025/2026", "2026/2027" })
            CompetitionFor(season);

        HomePlayer = AddPlayer("Joueur Domicile", "Forward", HomeClubId);
        HomePlayer2 = AddPlayer("Milieu Domicile", "Midfielder", HomeClubId);
        AwayPlayer = AddPlayer("Joueur Extérieur", "Defender", AwayClubId);
    }

    public DatabaseConnectionFactory Factory { get; }
    public SqlitePlayerRepository Players { get; }
    public SqliteMatchRepository Matches { get; }
    public SqliteMatchEventRepository Events { get; }
    public SqliteMatchPerformanceRepository Performances { get; }
    public SqlitePitchEventRepository PitchEvents { get; }
    public SqlitePlayerMatchRatingRepository Ratings { get; }
    public SqlitePlayerSeasonStatRepository SeasonStats { get; }
    public SqliteMatchReferenceDataReader References { get; }

    public Guid LeagueId { get; } = Guid.NewGuid();

    /// <summary>Compétition « Ligue Test » de la saison par défaut (2025/2026).</summary>
    public Guid CompetitionId => CompetitionFor("2025/2026");

    private readonly Dictionary<string, Guid> _competitions = new(StringComparer.Ordinal);

    /// <summary>Depuis la migration 8, un match appartient à une compétition (ligue + saison).</summary>
    public Guid CompetitionFor(string season)
    {
        if (_competitions.TryGetValue(season, out Guid id)) return id;
        id = Guid.NewGuid();
        Execute("INSERT INTO Competitions (Id, LeagueId, Name, Season, Country) VALUES ($a, $b, 'Ligue Test', $s, 'FR');",
            ("$a", id), ("$b", LeagueId), ("$s", season));
        _competitions[season] = id;
        return id;
    }
    public Guid HomeClubId { get; } = Guid.NewGuid();
    public Guid AwayClubId { get; } = Guid.NewGuid();
    public Guid AnalystId { get; } = Guid.NewGuid();
    public Player HomePlayer { get; }
    public Player HomePlayer2 { get; }
    public Player AwayPlayer { get; }

    public Match NewMatch(
        MatchStatus status = MatchStatus.Finished,
        int? homeScore = 2,
        int? awayScore = 1,
        string season = "2025/2026",
        DateTimeOffset? kickoff = null) => new()
    {
        CompetitionId = CompetitionFor(season),
        Season = season,
        Round = "J1",
        HomeClubId = HomeClubId,
        AwayClubId = AwayClubId,
        HomeTeamName = "Équipe première",
        AwayTeamName = "Équipe première",
        KickoffAt = kickoff ?? new DateTimeOffset(2025, 9, 14, 15, 0, 0, TimeSpan.Zero),
        Stadium = "Stade Test",
        Status = status,
        HomeScore = homeScore,
        AwayScore = awayScore,
        HomeFormation = "4-3-3",
        AwayFormation = "4-4-2"
    };

    public Player AddPlayer(string name, string position, Guid clubId)
    {
        var player = new Player
        {
            FullName = name,
            BirthDate = new DateOnly(2000, 1, 1),
            PrimaryPosition = position,
            ClubId = clubId
        };
        Players.Add(player);
        return player;
    }

    public void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = Factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value is Guid g ? g.ToString("D") : value);
        command.ExecuteNonQuery();
    }

    public object? Scalar(string sql, params (string Name, object Value)[] parameters)
    {
        using var connection = Factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value is Guid g ? g.ToString("D") : value);
        return command.ExecuteScalar();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (string file in new[] { _path, _path + "-shm", _path + "-wal" })
        {
            try { if (File.Exists(file)) File.Delete(file); }
            catch (IOException) { }
        }
    }
}

internal static class TestAssert
{
    public static void True(bool condition, string message)
    {
        if (!condition)
            throw new Exception(message);
    }

    public static void Throws<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException)
        {
            return;
        }
        throw new Exception(message);
    }
}
