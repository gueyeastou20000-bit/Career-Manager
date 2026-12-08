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
            // Les matchs sont rattachés à la compétition « Premier League 2026/2027 » (migration 8).
            Guid leagueId = FindGuid(connection, transaction,
                """
                SELECT c.Id FROM Competitions c JOIN Leagues l ON l.Id = c.LeagueId
                WHERE l.Name = 'Premier League' AND c.Season = '2026/2027'
                ORDER BY c.IsActive DESC, c.Id LIMIT 1;
                """);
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

            // Chronologie cohérente avec le score des deux matchs terminés.
            // Les buteurs sans fiche de performance restent non renseignés (PlayerId NULL).
            EnsureTimeline(connection, transaction, LiverpoolArsenalId, new[]
            {
                (0, 0, (int?)null, (Guid?)null, (Guid?)null, "Coup d'envoi"),
                (23, 4, 0, thomasId, null, "But de Thomas Moreau"),
                (45, 1, null, null, null, "Mi-temps"),
                (51, 4, 1, null, null, "But d'Arsenal (buteur non renseigné, donnée démo)"),
                (78, 4, 0, null, thomasId, "But de Liverpool, passe de Thomas Moreau (buteur non renseigné, donnée démo)"),
                (90, 3, null, null, null, "Fin du match")
            });
            EnsureTimeline(connection, transaction, CityNewcastleId, new[]
            {
                (0, 0, (int?)null, (Guid?)null, (Guid?)null, "Coup d'envoi"),
                (45, 1, null, null, null, "Mi-temps"),
                (64, 4, 0, null, null, "But de Manchester City (buteur non renseigné, donnée démo)"),
                (90, 3, null, null, null, "Fin du match")
            });

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static void EnsureTimeline(SqliteConnection connection, SqliteTransaction transaction, Guid matchId,
        (int Minute, int Type, int? Side, Guid? Player, Guid? Related, string Text)[] events)
    {
        using (var count = connection.CreateCommand())
        {
            count.Transaction = transaction;
            count.CommandText = "SELECT COUNT(*) FROM MatchEvents WHERE MatchId=$m;";
            count.Parameters.AddWithValue("$m", matchId.ToString("D"));
            if (Convert.ToInt64(count.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) > 0) return;
        }

        int sequence = 0;
        foreach (var e in events.OrderBy(e => e.Minute))
        {
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO MatchEvents(Id, MatchId, Type, Side, PlayerId, RelatedPlayerId, Minute, AddedTime, Sequence, Description, CreatedAt)
                VALUES($id, $m, $type, $side, $p, $r, $minute, 0, $seq, $text, $now);
                """;
            insert.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
            insert.Parameters.AddWithValue("$m", matchId.ToString("D"));
            insert.Parameters.AddWithValue("$type", e.Type);
            insert.Parameters.AddWithValue("$side", (object?)e.Side ?? DBNull.Value);
            insert.Parameters.AddWithValue("$p", (object?)e.Player?.ToString("D") ?? DBNull.Value);
            insert.Parameters.AddWithValue("$r", (object?)e.Related?.ToString("D") ?? DBNull.Value);
            insert.Parameters.AddWithValue("$minute", e.Minute);
            insert.Parameters.AddWithValue("$seq", ++sequence);
            insert.Parameters.AddWithValue("$text", e.Text);
            insert.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
            insert.ExecuteNonQuery();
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
