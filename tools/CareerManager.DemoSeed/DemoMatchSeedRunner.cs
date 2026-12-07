using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Development;

/// <summary>Adds a small, explicitly labelled set of match data for the Manager demo.</summary>
public sealed class DemoMatchSeedRunner(DatabaseConnectionFactory factory)
{
    private static readonly Guid LiverpoolArsenalId = Guid.Parse("69d75b21-9a5d-4a35-81ec-1ed43bd1f2f1");
    private static readonly Guid CityNewcastleId = Guid.Parse("f081aa20-49ee-4a76-8ff9-1e2617ab7c2d");
    private static readonly Guid LiverpoolNewcastleId = Guid.Parse("622ce129-52b8-4b60-927c-df3bb671ce10");
    private static readonly Guid ThomasPerformanceId = Guid.Parse("2b1783d7-7702-4e7d-9a2a-3218eae0f334");
    private static readonly Guid HugoPerformanceId = Guid.Parse("ad03c46f-2316-4326-9b75-cb0b1bd87327");
    private const string DemoMarker = "CareerManagerDemo synthetic sample";

    private readonly DatabaseConnectionFactory _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    public void Run()
    {
        using var connection = _factory.CreateOpenConnection();
        using var transaction = connection.BeginTransaction();
        try
        {
            Guid leagueId = FindGuid(connection, transaction,
                "SELECT Id FROM Leagues WHERE Name='Premier League';");
            Guid liverpoolId = FindClub(connection, transaction, "Liverpool");
            Guid arsenalId = FindClub(connection, transaction, "Arsenal");
            Guid cityId = FindClub(connection, transaction, "Manchester City");
            Guid newcastleId = FindClub(connection, transaction, "Newcastle United");
            Guid thomasId = FindPlayer(connection, transaction, "Thomas Moreau");
            Guid hugoId = FindPlayer(connection, transaction, "Hugo Lefèvre");

            var matches = new[]
            {
                new Match
                {
                    Id = LiverpoolArsenalId, CompetitionId = leagueId, Season = "2026/2027", Round = "Données démo 1",
                    HomeClubId = liverpoolId, AwayClubId = arsenalId, HomeTeamName = "Liverpool", AwayTeamName = "Arsenal",
                    KickoffAt = new DateTimeOffset(2026, 11, 14, 15, 0, 0, TimeSpan.Zero), Stadium = "Anfield",
                    Status = MatchStatus.Finished, HomeScore = 2, AwayScore = 1, HomeFormation = "4-3-3", AwayFormation = "4-2-3-1",
                    Notes = DemoMarker
                },
                new Match
                {
                    Id = CityNewcastleId, CompetitionId = leagueId, Season = "2026/2027", Round = "Données démo 2",
                    HomeClubId = cityId, AwayClubId = newcastleId, HomeTeamName = "Manchester City", AwayTeamName = "Newcastle United",
                    KickoffAt = new DateTimeOffset(2026, 11, 22, 17, 30, 0, TimeSpan.Zero), Stadium = "Etihad Stadium",
                    Status = MatchStatus.Finished, HomeScore = 1, AwayScore = 0, HomeFormation = "4-3-3", AwayFormation = "4-3-3",
                    Notes = DemoMarker
                },
                new Match
                {
                    Id = LiverpoolNewcastleId, CompetitionId = leagueId, Season = "2026/2027", Round = "À venir — données démo",
                    HomeClubId = liverpoolId, AwayClubId = newcastleId, HomeTeamName = "Liverpool", AwayTeamName = "Newcastle United",
                    KickoffAt = new DateTimeOffset(2027, 1, 10, 16, 0, 0, TimeSpan.Zero), Stadium = "Anfield",
                    Status = MatchStatus.Scheduled, Notes = DemoMarker
                }
            };

            foreach (Match match in matches)
                EnsureMatch(connection, transaction, match);

            EnsurePerformance(connection, transaction, new MatchPerformance
            {
                Id = ThomasPerformanceId, MatchId = LiverpoolArsenalId, PlayerId = thomasId,
                MatchDate = new DateOnly(2026, 11, 14), Opponent = "Arsenal", TeamSide = TeamSide.Home,
                IsStarter = true, Position = "AM", ShirtNumber = 10, MinutesPlayed = 87, Goals = 1,
                Assists = 1, Shots = 3, ShotsOnTarget = 2, PassesCompleted = 38, PassesAttempted = 45,
                ProgressivePasses = 5, Interceptions = 1, Tackles = 2, DuelsWon = 4, DuelsTotal = 7,
                ExpectedGoals = 0.62, DistanceKm = 10.4
            });
            EnsurePerformance(connection, transaction, new MatchPerformance
            {
                Id = HugoPerformanceId, MatchId = CityNewcastleId, PlayerId = hugoId,
                MatchDate = new DateOnly(2026, 11, 22), Opponent = "Newcastle United", TeamSide = TeamSide.Home,
                IsStarter = true, Position = "GK", ShirtNumber = 1, MinutesPlayed = 90,
                PassesCompleted = 24, PassesAttempted = 28, ProgressivePasses = 2, Interceptions = 1,
                DuelsWon = 1, DuelsTotal = 1, DistanceKm = 4.8
            });

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void EnsureMatch(SqliteConnection connection, SqliteTransaction transaction, Match match)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT Notes FROM Matches WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", match.Id.ToString("D"));
        object? existing = command.ExecuteScalar();
        if (existing is string notes)
        {
            if (notes != DemoMarker)
                throw new InvalidOperationException("Un identifiant de match démo est déjà utilisé par une donnée différente.");
            return;
        }
        SqliteMatchRepository.Insert(connection, transaction, match);
    }

    private static void EnsurePerformance(SqliteConnection connection, SqliteTransaction transaction, MatchPerformance performance)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT COUNT(*) FROM MatchPerformances WHERE Id=$id;";
        command.Parameters.AddWithValue("$id", performance.Id.ToString("D"));
        if (Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) != 0) return;
        SqliteMatchPerformanceRepository.Insert(connection, transaction, performance);
    }

    private static Guid FindClub(SqliteConnection connection, SqliteTransaction transaction, string name) =>
        FindGuid(connection, transaction, "SELECT Id FROM Clubs WHERE Name=$name COLLATE NOCASE;", ("$name", name));

    private static Guid FindPlayer(SqliteConnection connection, SqliteTransaction transaction, string name) =>
        FindGuid(connection, transaction, "SELECT Id FROM Players WHERE FullName=$name COLLATE NOCASE;", ("$name", name));

    private static Guid FindGuid(SqliteConnection connection, SqliteTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var (name, value) in parameters) command.Parameters.AddWithValue(name, value);
        object? result = command.ExecuteScalar();
        return result is string text && Guid.TryParse(text, out Guid id)
            ? id
            : throw new InvalidDataException("Une donnée de référence requise pour les matchs démo est absente.");
    }
}
