using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class ClubRepository
{
    private readonly DbConnectionFactory _factory;

    public ClubRepository(DbConnectionFactory factory) => _factory = factory;

    public async Task<IReadOnlyList<(Club Club, string? LeagueName)>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT c.*, l.Name AS LeagueName
            FROM Clubs c
            LEFT JOIN Leagues l ON c.LeagueId = l.Id
            ORDER BY c.Name ASC";
        using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<(Club, string?)>();
        while (await reader.ReadAsync(ct))
        {
            list.Add((Map(reader), reader.IsDBNull(reader.GetOrdinal("LeagueName")) ? null : reader.GetString(reader.GetOrdinal("LeagueName"))));
        }

        return list;
    }

    public async Task<(Club Club, string? LeagueName)?> FindByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT c.*, l.Name AS LeagueName
            FROM Clubs c
            LEFT JOIN Leagues l ON c.LeagueId = l.Id
            WHERE c.Id = $id
            LIMIT 1";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return (Map(reader), reader.IsDBNull(reader.GetOrdinal("LeagueName")) ? null : reader.GetString(reader.GetOrdinal("LeagueName")));
    }

    public async Task AddAsync(Club club, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO Clubs (Id, LeagueId, Name, Country, City, LogoPath, LogoUpdatedAt)
            VALUES ($id, $leagueId, $name, $country, $city, $logo, $logoAt)";
        BindParams(cmd, club);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateAsync(Club club, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE Clubs
            SET LeagueId = $leagueId,
                Name = $name,
                Country = $country,
                City = $city,
                LogoPath = $logo,
                LogoUpdatedAt = $logoAt
            WHERE Id = $id";
        BindParams(cmd, club);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM Clubs WHERE Id = $id";
        cmd.Parameters.AddWithValue("$id", id.ToString());
        return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    private static void BindParams(SqliteCommand cmd, Club club)
    {
        cmd.Parameters.AddWithValue("$id", club.Id.ToString());
        cmd.Parameters.AddWithValue("$leagueId", (object?)club.LeagueId?.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$name", club.Name);
        cmd.Parameters.AddWithValue("$country", club.Country);
        cmd.Parameters.AddWithValue("$city", club.City);
        cmd.Parameters.AddWithValue("$logo", (object?)club.LogoPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$logoAt", (object?)club.LogoUpdatedAt?.ToString("O") ?? DBNull.Value);
    }

    internal static Club Map(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(r.GetOrdinal("Id"))),
        LeagueId = r.IsDBNull(r.GetOrdinal("LeagueId")) ? null
            : Guid.Parse(r.GetString(r.GetOrdinal("LeagueId"))),
        Name = r.GetString(r.GetOrdinal("Name")),
        Country = r.IsDBNull(r.GetOrdinal("Country")) ? string.Empty : r.GetString(r.GetOrdinal("Country")),
        City = r.IsDBNull(r.GetOrdinal("City")) ? string.Empty : r.GetString(r.GetOrdinal("City")),
        LogoPath = r.IsDBNull(r.GetOrdinal("LogoPath")) ? null : r.GetString(r.GetOrdinal("LogoPath")),
        LogoUpdatedAt = r.IsDBNull(r.GetOrdinal("LogoUpdatedAt")) ? null
            : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("LogoUpdatedAt")))
    };
}
