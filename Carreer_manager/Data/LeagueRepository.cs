using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class LeagueRepository
{
    private readonly DbConnectionFactory _factory;

    public LeagueRepository(DbConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<(League League, int ClubsCount, int CompetitionsCount)>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT l.*,
                   (SELECT COUNT(1) FROM Clubs c WHERE c.LeagueId = l.Id) AS ClubsCount,
                   (SELECT COUNT(1) FROM Competitions cp WHERE cp.LeagueId = l.Id) AS CompetitionsCount
            FROM Leagues l
            ORDER BY l.Tier ASC, l.Name ASC";
        using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<(League, int, int)>();
        while (await reader.ReadAsync(ct))
        {
            list.Add((
                Map(reader),
                reader.GetInt32(reader.GetOrdinal("ClubsCount")),
                reader.GetInt32(reader.GetOrdinal("CompetitionsCount"))
            ));
        }

        return list;
    }

    public async Task<(League League, int ClubsCount, int CompetitionsCount)?> FindByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT l.*,
                   (SELECT COUNT(1) FROM Clubs c WHERE c.LeagueId = l.Id) AS ClubsCount,
                   (SELECT COUNT(1) FROM Competitions cp WHERE cp.LeagueId = l.Id) AS CompetitionsCount
            FROM Leagues l
            WHERE l.Id = $id
            LIMIT 1";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return (
            Map(reader),
            reader.GetInt32(reader.GetOrdinal("ClubsCount")),
            reader.GetInt32(reader.GetOrdinal("CompetitionsCount"))
        );
    }

    public async Task AddAsync(League league, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO Leagues (Id, Name, Country, Tier, LogoPath, LogoUpdatedAt)
            VALUES ($id, $name, $country, $tier, $logo, $logoAt)";
        BindParams(cmd, league);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateAsync(League league, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE Leagues
            SET Name = $name,
                Country = $country,
                Tier = $tier,
                LogoPath = $logo,
                LogoUpdatedAt = $logoAt
            WHERE Id = $id";
        BindParams(cmd, league);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Leagues WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    private static void BindParams(SqliteCommand cmd, League league)
    {
        cmd.Parameters.AddWithValue("$id", league.Id.ToString());
        cmd.Parameters.AddWithValue("$name", league.Name);
        cmd.Parameters.AddWithValue("$country", league.Country);
        cmd.Parameters.AddWithValue("$tier", league.Tier);
        cmd.Parameters.AddWithValue("$logo", (object?)league.LogoPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$logoAt", (object?)league.LogoUpdatedAt?.ToString("O") ?? DBNull.Value);
    }

    private static League Map(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(r.GetOrdinal("Id"))),
        Name = r.GetString(r.GetOrdinal("Name")),
        Country = r.IsDBNull(r.GetOrdinal("Country")) ? string.Empty : r.GetString(r.GetOrdinal("Country")),
        Tier = r.GetInt32(r.GetOrdinal("Tier")),
        LogoPath = r.IsDBNull(r.GetOrdinal("LogoPath")) ? null : r.GetString(r.GetOrdinal("LogoPath")),
        LogoUpdatedAt = r.IsDBNull(r.GetOrdinal("LogoUpdatedAt")) ? null
            : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("LogoUpdatedAt")))
    };
}
