using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class SessionRepository
{
    private readonly DbConnectionFactory _factory;

    public SessionRepository(DbConnectionFactory factory) => _factory = factory;

    public async Task AddAsync(UserSession session, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO UserSessions
                (Id, UserId, SessionToken, CreatedAt, ExpiresAt, LastActivityAt, RevokedAt, DeviceName)
            VALUES
                ($id, $uid, $token, $created, $expires, $activity, $revoked, $device)";
        cmd.Parameters.AddWithValue("$id", session.Id.ToString());
        cmd.Parameters.AddWithValue("$uid", session.UserId.ToString());
        cmd.Parameters.AddWithValue("$token", session.SessionToken);
        cmd.Parameters.AddWithValue("$created", session.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("$expires", session.ExpiresAt.ToString("O"));
        cmd.Parameters.AddWithValue("$activity", session.LastActivityAt.ToString("O"));
        cmd.Parameters.AddWithValue("$revoked", (object?)session.RevokedAt?.ToString("O") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$device", session.DeviceName);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<UserSession?> FindByIdAsync(Guid sessionId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM UserSessions WHERE Id = $id LIMIT 1";
        cmd.Parameters.AddWithValue("$id", sessionId.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    public async Task<IReadOnlyList<UserSession>> GetByUserAsync(Guid userId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM UserSessions WHERE UserId = $uid ORDER BY CreatedAt DESC LIMIT 25";
        cmd.Parameters.AddWithValue("$uid", userId.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<UserSession>();
        while (await reader.ReadAsync(ct))
        {
            list.Add(Map(reader));
        }

        return list;
    }

    public async Task RenewAsync(Guid sessionId, DateTimeOffset newExpiresAt, DateTimeOffset activityAt, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE UserSessions
            SET ExpiresAt = $expires,
                LastActivityAt = $activity
            WHERE Id = $id AND RevokedAt IS NULL";
        cmd.Parameters.AddWithValue("$expires", newExpiresAt.ToString("O"));
        cmd.Parameters.AddWithValue("$activity", activityAt.ToString("O"));
        cmd.Parameters.AddWithValue("$id", sessionId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> RevokeAsync(Guid sessionId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE UserSessions
            SET RevokedAt = $revoked
            WHERE Id = $id AND RevokedAt IS NULL";
        cmd.Parameters.AddWithValue("$revoked", DateTimeOffset.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$id", sessionId.ToString());
        int affected = await cmd.ExecuteNonQueryAsync(ct);
        return affected > 0;
    }

    public async Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE UserSessions
            SET RevokedAt = $revoked
            WHERE UserId = $uid AND RevokedAt IS NULL";
        cmd.Parameters.AddWithValue("$revoked", DateTimeOffset.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$uid", userId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static UserSession Map(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(r.GetOrdinal("Id"))),
        UserId = Guid.Parse(r.GetString(r.GetOrdinal("UserId"))),
        SessionToken = r.GetString(r.GetOrdinal("SessionToken")),
        CreatedAt = DateTimeOffset.Parse(r.GetString(r.GetOrdinal("CreatedAt"))),
        ExpiresAt = DateTimeOffset.Parse(r.GetString(r.GetOrdinal("ExpiresAt"))),
        LastActivityAt = DateTimeOffset.Parse(r.GetString(r.GetOrdinal("LastActivityAt"))),
        RevokedAt = r.IsDBNull(r.GetOrdinal("RevokedAt")) ? null
            : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("RevokedAt"))),
        DeviceName = r.IsDBNull(r.GetOrdinal("DeviceName")) ? string.Empty : r.GetString(r.GetOrdinal("DeviceName"))
    };
}
