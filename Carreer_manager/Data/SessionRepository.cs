using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class SessionRepository
{
    private readonly DatabaseConnectionFactory _factory;
    public SessionRepository(DatabaseConnectionFactory factory) => _factory = factory;

    public async Task AddAsync(UserSession session, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO UserSessions(Id,UserId,SessionToken,CreatedAt,ExpiresAt,LastActivityAt,RevokedAt,DeviceName) VALUES($id,$uid,$token,$created,$expires,$activity,$revoked,$device)";
        cmd.Parameters.AddWithValue("$id", session.Id.ToString("D")); cmd.Parameters.AddWithValue("$uid", session.UserId.ToString("D")); // Seule l'empreinte SHA-256 du jeton est enregistrée, jamais le jeton lui-même.
        cmd.Parameters.AddWithValue("$token", Carreer_manager.Data.Migrations.DataIntegrityMigration.HashSessionToken(session.SessionToken));
        cmd.Parameters.AddWithValue("$created", session.CreatedAt.ToString("O")); cmd.Parameters.AddWithValue("$expires", session.ExpiresAt.ToString("O")); cmd.Parameters.AddWithValue("$activity", session.LastActivityAt.ToString("O"));
        cmd.Parameters.AddWithValue("$revoked", (object?)session.RevokedAt?.ToString("O") ?? DBNull.Value); cmd.Parameters.AddWithValue("$device", session.DeviceName);
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<UserSession?> FindByIdAsync(Guid id, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT * FROM UserSessions WHERE Id=$id LIMIT 1"; cmd.Parameters.AddWithValue("$id", id.ToString("D"));
        using var r = await cmd.ExecuteReaderAsync(ct); return await r.ReadAsync(ct) ? Map(r) : null;
    }

    public async Task<IReadOnlyList<UserSession>> GetByUserAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT * FROM UserSessions WHERE UserId=$uid ORDER BY CreatedAt DESC LIMIT 25"; cmd.Parameters.AddWithValue("$uid", userId.ToString("D"));
        using var r = await cmd.ExecuteReaderAsync(ct); var list = new List<UserSession>(); while (await r.ReadAsync(ct)) list.Add(Map(r)); return list;
    }

    public async Task RenewAsync(Guid id, DateTimeOffset expiry, DateTimeOffset activity, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = "UPDATE UserSessions SET ExpiresAt=$expires,LastActivityAt=$activity WHERE Id=$id AND RevokedAt IS NULL";
        cmd.Parameters.AddWithValue("$expires", expiry.ToString("O")); cmd.Parameters.AddWithValue("$activity", activity.ToString("O")); cmd.Parameters.AddWithValue("$id", id.ToString("D")); await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task<bool> RevokeAsync(Guid id, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = "UPDATE UserSessions SET RevokedAt=$at WHERE Id=$id AND RevokedAt IS NULL";
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O")); cmd.Parameters.AddWithValue("$id", id.ToString("D")); return await cmd.ExecuteNonQueryAsync(ct) > 0;
    }

    public async Task RevokeAllForUserAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = "UPDATE UserSessions SET RevokedAt=$at WHERE UserId=$uid AND RevokedAt IS NULL";
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O")); cmd.Parameters.AddWithValue("$uid", userId.ToString("D")); await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Révoque les sessions expirées et supprime celles expirées depuis plus de 30 jours.</summary>
    public async Task<int> PurgeExpiredAsync(CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection();
        using var revoke = c.CreateCommand();
        revoke.CommandText = "UPDATE UserSessions SET RevokedAt=ExpiresAt WHERE RevokedAt IS NULL AND ExpiresAt < $now";
        revoke.Parameters.AddWithValue("$now", DateTimeOffset.UtcNow.ToString("O"));
        await revoke.ExecuteNonQueryAsync(ct);
        using var purge = c.CreateCommand();
        purge.CommandText = "DELETE FROM UserSessions WHERE ExpiresAt < $before";
        purge.Parameters.AddWithValue("$before", DateTimeOffset.UtcNow.AddDays(-Carreer_manager.Data.Migrations.DataIntegrityMigration.ExpiredSessionRetentionDays).ToString("O"));
        return await purge.ExecuteNonQueryAsync(ct);
    }

    private static UserSession Map(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(r.GetOrdinal("Id"))), UserId = Guid.Parse(r.GetString(r.GetOrdinal("UserId"))), SessionToken = r.GetString(r.GetOrdinal("SessionToken")),
        CreatedAt = DateTimeOffset.Parse(r.GetString(r.GetOrdinal("CreatedAt"))), ExpiresAt = DateTimeOffset.Parse(r.GetString(r.GetOrdinal("ExpiresAt"))), LastActivityAt = DateTimeOffset.Parse(r.GetString(r.GetOrdinal("LastActivityAt"))),
        RevokedAt = r.IsDBNull(r.GetOrdinal("RevokedAt")) ? null : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("RevokedAt"))), DeviceName = r.GetString(r.GetOrdinal("DeviceName"))
    };
}
