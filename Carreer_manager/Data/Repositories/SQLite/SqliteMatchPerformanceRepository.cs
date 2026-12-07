using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using static Carreer_manager.Data.Repositories.SQLite.MatchSqliteValues;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Implémentation SQLite des performances individuelles objectives.
/// </summary>
public sealed class SqliteMatchPerformanceRepository : IMatchPerformanceRepository
{
    private const string Columns = """
        Id, PlayerId, MatchId, MatchDate, Opponent, TeamSide, IsStarter, Position,
        ShirtNumber, FormationX, FormationY, MinutesPlayed, Goals, Assists, Shots,
        ShotsOnTarget, PassesCompleted, PassesAttempted, ProgressivePasses,
        Interceptions, Tackles, DuelsWon, DuelsTotal, ExpectedGoals, HasExpectedGoals,
        DistanceKm, HasDistance
        """;

    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqliteMatchPerformanceRepository(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public MatchPerformance? GetById(Guid id) =>
        QuerySingle("Id = $id", ("$id", Id(id)));

    public MatchPerformance? GetByMatchAndPlayer(Guid matchId, Guid playerId) =>
        QuerySingle("MatchId = $matchId AND PlayerId = $playerId",
            ("$matchId", Id(matchId)), ("$playerId", Id(playerId)));

    public IReadOnlyList<MatchPerformance> GetByMatchId(Guid matchId) =>
        Query("MatchId = $matchId ORDER BY TeamSide, IsStarter DESC, ShirtNumber, Id",
            ("$matchId", Id(matchId)));

    public IReadOnlyList<MatchPerformance> GetByPlayerId(Guid playerId) =>
        Query("PlayerId = $playerId ORDER BY MatchDate, Id",
            ("$playerId", Id(playerId)));

    public void Add(MatchPerformance performance)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        Insert(connection, null, performance);
    }

    public void Update(MatchPerformance performance)
    {
        ArgumentNullException.ThrowIfNull(performance);
        RequireId(performance.Id, "de la performance");

        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE MatchPerformances
            SET PlayerId = $playerId, MatchId = $matchId, MatchDate = $matchDate,
                Opponent = $opponent, TeamSide = $teamSide, IsStarter = $isStarter,
                Position = $position, ShirtNumber = $shirtNumber,
                FormationX = $formationX, FormationY = $formationY,
                MinutesPlayed = $minutes, Goals = $goals, Assists = $assists,
                Shots = $shots, ShotsOnTarget = $shotsOnTarget,
                PassesCompleted = $passesCompleted, PassesAttempted = $passesAttempted,
                ProgressivePasses = $progressivePasses, Interceptions = $interceptions,
                Tackles = $tackles, DuelsWon = $duelsWon, DuelsTotal = $duelsTotal,
                ExpectedGoals = $xg, HasExpectedGoals = $hasXg,
                DistanceKm = $distance, HasDistance = $hasDistance
            WHERE Id = $id;
            """;
        AddParameters(command, performance);

        if (command.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException($"Aucune performance trouvée avec l'identifiant {performance.Id}.");
    }

    public bool Delete(Guid id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM MatchPerformances WHERE Id = $id;";
        command.Parameters.AddWithValue("$id", Id(id));
        return command.ExecuteNonQuery() > 0;
    }

    internal static void Insert(
        SqliteConnection connection, SqliteTransaction? transaction, MatchPerformance performance)
    {
        ArgumentNullException.ThrowIfNull(performance);
        RequireId(performance.Id, "de la performance");
        RequireId(performance.PlayerId, "du joueur");

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = $"""
            INSERT INTO MatchPerformances ({Columns})
            VALUES ($id, $playerId, $matchId, $matchDate, $opponent, $teamSide, $isStarter,
                    $position, $shirtNumber, $formationX, $formationY, $minutes, $goals,
                    $assists, $shots, $shotsOnTarget, $passesCompleted, $passesAttempted,
                    $progressivePasses, $interceptions, $tackles, $duelsWon, $duelsTotal,
                    $xg, $hasXg, $distance, $hasDistance);
            """;
        AddParameters(command, performance);
        command.ExecuteNonQuery();
    }

    private MatchPerformance? QuerySingle(string where, params (string Name, object Value)[] parameters) =>
        Query(where, parameters).FirstOrDefault();

    private List<MatchPerformance> Query(string whereAndOrder, params (string Name, object Value)[] parameters)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT {Columns} FROM MatchPerformances WHERE {whereAndOrder};";
        foreach (var (name, value) in parameters)
            command.Parameters.AddWithValue(name, value);

        var list = new List<MatchPerformance>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            list.Add(Read(reader));
        return list;
    }

    private static void AddParameters(SqliteCommand command, MatchPerformance p)
    {
        command.Parameters.AddWithValue("$id", Id(p.Id));
        command.Parameters.AddWithValue("$playerId", Id(p.PlayerId));
        command.Parameters.AddWithValue("$matchId", Id(p.MatchId));
        command.Parameters.AddWithValue("$matchDate", Date(p.MatchDate));
        command.Parameters.AddWithValue("$opponent", p.Opponent);
        command.Parameters.AddWithValue("$teamSide", EnumValue(p.TeamSide));
        command.Parameters.AddWithValue("$isStarter", p.IsStarter ? 1 : 0);
        command.Parameters.AddWithValue("$position", p.Position);
        command.Parameters.AddWithValue("$shirtNumber", NullableValue(p.ShirtNumber));
        command.Parameters.AddWithValue("$formationX", NullableValue(p.FormationX));
        command.Parameters.AddWithValue("$formationY", NullableValue(p.FormationY));
        command.Parameters.AddWithValue("$minutes", p.MinutesPlayed);
        command.Parameters.AddWithValue("$goals", p.Goals);
        command.Parameters.AddWithValue("$assists", p.Assists);
        command.Parameters.AddWithValue("$shots", p.Shots);
        command.Parameters.AddWithValue("$shotsOnTarget", p.ShotsOnTarget);
        command.Parameters.AddWithValue("$passesCompleted", p.PassesCompleted);
        command.Parameters.AddWithValue("$passesAttempted", p.PassesAttempted);
        command.Parameters.AddWithValue("$progressivePasses", p.ProgressivePasses);
        command.Parameters.AddWithValue("$interceptions", p.Interceptions);
        command.Parameters.AddWithValue("$tackles", p.Tackles);
        command.Parameters.AddWithValue("$duelsWon", p.DuelsWon);
        command.Parameters.AddWithValue("$duelsTotal", p.DuelsTotal);
        // Colonnes historiques NOT NULL : 0 + indicateur de disponibilité.
        command.Parameters.AddWithValue("$xg", p.ExpectedGoals ?? 0.0);
        command.Parameters.AddWithValue("$hasXg", p.ExpectedGoals.HasValue ? 1 : 0);
        command.Parameters.AddWithValue("$distance", p.DistanceKm ?? 0.0);
        command.Parameters.AddWithValue("$hasDistance", p.DistanceKm.HasValue ? 1 : 0);
    }

    private static MatchPerformance Read(SqliteDataReader r) => new()
    {
        Id = ReadGuid(r, 0),
        PlayerId = ReadGuid(r, 1),
        MatchId = ReadNullableGuid(r, 2),
        MatchDate = ReadDateOnly(r, 3),
        Opponent = r.GetString(4),
        TeamSide = ReadNullableEnum<TeamSide>(r, 5),
        IsStarter = r.GetInt64(6) != 0,
        Position = r.GetString(7),
        ShirtNumber = ReadNullableInt(r, 8),
        FormationX = ReadNullableDouble(r, 9),
        FormationY = ReadNullableDouble(r, 10),
        MinutesPlayed = r.GetInt32(11),
        Goals = r.GetInt32(12),
        Assists = r.GetInt32(13),
        Shots = r.GetInt32(14),
        ShotsOnTarget = r.GetInt32(15),
        PassesCompleted = r.GetInt32(16),
        PassesAttempted = r.GetInt32(17),
        ProgressivePasses = r.GetInt32(18),
        Interceptions = r.GetInt32(19),
        Tackles = r.GetInt32(20),
        DuelsWon = r.GetInt32(21),
        DuelsTotal = r.GetInt32(22),
        ExpectedGoals = r.GetInt64(24) != 0 ? r.GetDouble(23) : null,
        DistanceKm = r.GetInt64(26) != 0 ? r.GetDouble(25) : null
    };
}
