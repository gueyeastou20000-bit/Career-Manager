using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class CompetitionRepository
{
    private readonly DbConnectionFactory _factory;

    public CompetitionRepository(DbConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<(Competition Competition, string? LeagueName, int ParticipatingClubsCount)>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT cp.*,
                   l.Name AS LeagueName,
                   (SELECT COUNT(1) FROM CompetitionClubs cc WHERE cc.CompetitionId = cp.Id) AS ClubsCount
            FROM Competitions cp
            LEFT JOIN Leagues l ON cp.LeagueId = l.Id
            ORDER BY cp.Season DESC, cp.Name ASC";
        using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<(Competition, string?, int)>();
        while (await reader.ReadAsync(ct))
        {
            list.Add((
                Map(reader),
                reader.IsDBNull(reader.GetOrdinal("LeagueName")) ? null : reader.GetString(reader.GetOrdinal("LeagueName")),
                reader.GetInt32(reader.GetOrdinal("ClubsCount"))
            ));
        }

        return list;
    }

    public async Task<(Competition Competition, string? LeagueName, int ParticipatingClubsCount)?> FindByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT cp.*,
                   l.Name AS LeagueName,
                   (SELECT COUNT(1) FROM CompetitionClubs cc WHERE cc.CompetitionId = cp.Id) AS ClubsCount
            FROM Competitions cp
            LEFT JOIN Leagues l ON cp.LeagueId = l.Id
            WHERE cp.Id = $id
            LIMIT 1";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return (
            Map(reader),
            reader.IsDBNull(reader.GetOrdinal("LeagueName")) ? null : reader.GetString(reader.GetOrdinal("LeagueName")),
            reader.GetInt32(reader.GetOrdinal("ClubsCount"))
        );
    }

    public async Task<IReadOnlyList<(Competition Competition, string? LeagueName, int ParticipatingClubsCount)>> GetForClubAsync(Guid clubId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT DISTINCT cp.*,
                   l.Name AS LeagueName,
                   (SELECT COUNT(1) FROM CompetitionClubs cc2 WHERE cc2.CompetitionId = cp.Id) AS ClubsCount
            FROM Competitions cp
            LEFT JOIN Leagues l ON cp.LeagueId = l.Id
            LEFT JOIN CompetitionClubs cc ON cc.CompetitionId = cp.Id
            LEFT JOIN Clubs c ON c.Id = $clubId
            WHERE cc.ClubId = $clubId
               OR (cp.LeagueId IS NOT NULL AND c.LeagueId = cp.LeagueId)
            ORDER BY cp.Season DESC, cp.Name ASC";
        cmd.Parameters.AddWithValue("$clubId", clubId.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<(Competition, string?, int)>();
        while (await reader.ReadAsync(ct))
        {
            list.Add((
                Map(reader),
                reader.IsDBNull(reader.GetOrdinal("LeagueName")) ? null : reader.GetString(reader.GetOrdinal("LeagueName")),
                reader.GetInt32(reader.GetOrdinal("ClubsCount"))
            ));
        }

        return list;
    }

    public async Task AddAsync(Competition competition, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO Competitions
                (Id, LeagueId, Name, Season, Type, Country, StartDate, EndDate, IsActive, LogoPath, LogoUpdatedAt)
            VALUES
                ($id, $leagueId, $name, $season, $type, $country, $start, $end, $active, $logo, $logoAt)";
        BindParams(cmd, competition);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateAsync(Competition competition, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE Competitions
            SET LeagueId = $leagueId,
                Name = $name,
                Season = $season,
                Type = $type,
                Country = $country,
                StartDate = $start,
                EndDate = $end,
                IsActive = $active,
                LogoPath = $logo,
                LogoUpdatedAt = $logoAt
            WHERE Id = $id";
        BindParams(cmd, competition);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Competitions WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task AssignClubAsync(Guid competitionId, Guid clubId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT OR IGNORE INTO CompetitionClubs (CompetitionId, ClubId)
            VALUES ($cpId, $clubId)";
        cmd.Parameters.AddWithValue("$cpId", competitionId.ToString());
        cmd.Parameters.AddWithValue("$clubId", clubId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task RemoveClubAsync(Guid competitionId, Guid clubId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM CompetitionClubs WHERE CompetitionId = $cpId AND ClubId = $clubId";
        cmd.Parameters.AddWithValue("$cpId", competitionId.ToString());
        cmd.Parameters.AddWithValue("$clubId", clubId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<(Club Club, string? LeagueName)>> GetClubsInCompetitionAsync(Guid competitionId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT c.*, l.Name AS LeagueName
            FROM Clubs c
            INNER JOIN CompetitionClubs cc ON cc.ClubId = c.Id
            LEFT JOIN Leagues l ON c.LeagueId = l.Id
            WHERE cc.CompetitionId = $cpId
            ORDER BY c.Name ASC";
        cmd.Parameters.AddWithValue("$cpId", competitionId.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<(Club, string?)>();
        while (await reader.ReadAsync(ct))
        {
            list.Add((ClubRepository.Map(reader), reader.IsDBNull(reader.GetOrdinal("LeagueName")) ? null : reader.GetString(reader.GetOrdinal("LeagueName"))));
        }

        return list;
    }

    private static void BindParams(SqliteCommand cmd, Competition cp)
    {
        cmd.Parameters.AddWithValue("$id", cp.Id.ToString());
        cmd.Parameters.AddWithValue("$leagueId", (object?)cp.LeagueId?.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$name", cp.Name);
        cmd.Parameters.AddWithValue("$season", cp.Season);
        cmd.Parameters.AddWithValue("$type", (int)cp.Type);
        cmd.Parameters.AddWithValue("$country", cp.Country);
        cmd.Parameters.AddWithValue("$start", (object?)cp.StartDate?.ToString("O") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$end", (object?)cp.EndDate?.ToString("O") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$active", cp.IsActive ? 1 : 0);
        cmd.Parameters.AddWithValue("$logo", (object?)cp.LogoPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$logoAt", (object?)cp.LogoUpdatedAt?.ToString("O") ?? DBNull.Value);
    }

    private static Competition Map(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(r.GetOrdinal("Id"))),
        LeagueId = r.IsDBNull(r.GetOrdinal("LeagueId")) ? null
            : Guid.Parse(r.GetString(r.GetOrdinal("LeagueId"))),
        Name = r.GetString(r.GetOrdinal("Name")),
        Season = r.GetString(r.GetOrdinal("Season")),
        Type = (CompetitionType)r.GetInt32(r.GetOrdinal("Type")),
        Country = r.IsDBNull(r.GetOrdinal("Country")) ? string.Empty : r.GetString(r.GetOrdinal("Country")),
        StartDate = r.IsDBNull(r.GetOrdinal("StartDate")) ? null
            : DateOnly.Parse(r.GetString(r.GetOrdinal("StartDate"))),
        EndDate = r.IsDBNull(r.GetOrdinal("EndDate")) ? null
            : DateOnly.Parse(r.GetString(r.GetOrdinal("EndDate"))),
        IsActive = r.GetInt32(r.GetOrdinal("IsActive")) == 1,
        LogoPath = r.IsDBNull(r.GetOrdinal("LogoPath")) ? null : r.GetString(r.GetOrdinal("LogoPath")),
        LogoUpdatedAt = r.IsDBNull(r.GetOrdinal("LogoUpdatedAt")) ? null
            : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("LogoUpdatedAt")))
    };
}
