using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class UserRepository
{
    private readonly DbConnectionFactory _factory;

    public UserRepository(DbConnectionFactory factory) => _factory = factory;

    public async Task<bool> EmailExistsAsync(string email, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT COUNT(1) FROM Users WHERE Email = $email COLLATE NOCASE";
        cmd.Parameters.AddWithValue("$email", email.Trim());
        var count = Convert.ToInt64(await cmd.ExecuteScalarAsync(ct));
        return count > 0;
    }

    public async Task AddAsync(User user, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO Users
                (Id, OrganizationId, LinkedPlayerId, FullName, Email, PasswordHash,
                 PhotoPath, PhotoUpdatedAt, Role, Status, IsActive, CreatedAt, LastLoginAt, EmailVerifiedAt)
            VALUES
                ($id, $org, $player, $name, $email, $pwd,
                 $photo, $photoAt, $role, $status, $isActive, $created, $lastLogin, $emailVerified)";
        cmd.Parameters.AddWithValue("$id", user.Id.ToString());
        cmd.Parameters.AddWithValue("$org", (object?)user.OrganizationId?.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$player", (object?)user.LinkedPlayerId?.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$name", user.FullName);
        cmd.Parameters.AddWithValue("$email", user.Email);
        cmd.Parameters.AddWithValue("$pwd", user.PasswordHash);
        cmd.Parameters.AddWithValue("$photo", (object?)user.PhotoPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$photoAt", (object?)user.PhotoUpdatedAt?.ToString("O") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$role", (int)user.Role);
        cmd.Parameters.AddWithValue("$status", (int)user.Status);
        cmd.Parameters.AddWithValue("$isActive", user.Status == AccountStatus.Active ? 1 : 0);
        cmd.Parameters.AddWithValue("$created", user.CreatedAt.ToString("O"));
        cmd.Parameters.AddWithValue("$lastLogin", (object?)user.LastLoginAt?.ToString("O") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$emailVerified", (object?)user.EmailVerifiedAt?.ToString("O") ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);

        if (user.OrganizationId.HasValue)
        {
            await AssignClubInternalAsync(conn, user.Id, user.OrganizationId.Value, isPrimary: true, ct);
        }
    }

    public async Task<User?> FindByEmailAsync(string email, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Users WHERE Email = $email COLLATE NOCASE LIMIT 1";
        cmd.Parameters.AddWithValue("$email", email.Trim());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    public async Task<User?> FindByIdAsync(Guid userId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Users WHERE Id = $id LIMIT 1";
        cmd.Parameters.AddWithValue("$id", userId.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? Map(reader) : null;
    }

    public async Task<IReadOnlyList<User>> GetAllAsync(CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT * FROM Users ORDER BY CreatedAt DESC, FullName ASC";
        using var reader = await cmd.ExecuteReaderAsync(ct);
        var list = new List<User>();
        while (await reader.ReadAsync(ct))
        {
            list.Add(Map(reader));
        }

        return list;
    }

    public async Task UpdateLastLoginAsync(Guid userId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Users SET LastLoginAt = $at WHERE Id = $id";
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$id", userId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateProfileAsync(Guid userId, string fullName, string? photoPath, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE Users
            SET FullName = $name,
                PhotoPath = $photo,
                PhotoUpdatedAt = $photoAt
            WHERE Id = $id";
        cmd.Parameters.AddWithValue("$name", fullName);
        cmd.Parameters.AddWithValue("$photo", (object?)photoPath ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$photoAt", photoPath is null ? DBNull.Value : DateTimeOffset.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$id", userId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdatePasswordHashAsync(Guid userId, string passwordHash, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Users SET PasswordHash = $hash WHERE Id = $id";
        cmd.Parameters.AddWithValue("$hash", passwordHash);
        cmd.Parameters.AddWithValue("$id", userId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateStatusAsync(Guid userId, AccountStatus status, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            UPDATE Users
            SET Status = $status,
                IsActive = $isActive,
                EmailVerifiedAt = COALESCE(EmailVerifiedAt, $verifiedAt)
            WHERE Id = $id";
        cmd.Parameters.AddWithValue("$status", (int)status);
        cmd.Parameters.AddWithValue("$isActive", status == AccountStatus.Active ? 1 : 0);
        cmd.Parameters.AddWithValue("$verifiedAt", status == AccountStatus.Active ? DateTimeOffset.UtcNow.ToString("O") : DBNull.Value);
        cmd.Parameters.AddWithValue("$id", userId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateRoleAsync(Guid userId, UserRole role, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Users SET Role = $role WHERE Id = $id";
        cmd.Parameters.AddWithValue("$role", (int)role);
        cmd.Parameters.AddWithValue("$id", userId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task UpdateOrganizationAsync(Guid userId, Guid? clubId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE Users SET OrganizationId = $org WHERE Id = $id";
        cmd.Parameters.AddWithValue("$org", (object?)clubId?.ToString() ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$id", userId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);

        if (clubId.HasValue)
        {
            await AssignClubInternalAsync(conn, userId, clubId.Value, isPrimary: true, ct);
        }
    }

    public async Task AssignClubAsync(Guid userId, Guid clubId, bool isPrimary = false, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        await AssignClubInternalAsync(conn, userId, clubId, isPrimary, ct);
        if (isPrimary)
        {
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "UPDATE Users SET OrganizationId = $org WHERE Id = $id";
            cmd.Parameters.AddWithValue("$org", clubId.ToString());
            cmd.Parameters.AddWithValue("$id", userId.ToString());
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    public async Task RemoveClubAsync(Guid userId, Guid clubId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM UserClubs WHERE UserId = $uid AND ClubId = $cid";
        cmd.Parameters.AddWithValue("$uid", userId.ToString());
        cmd.Parameters.AddWithValue("$cid", clubId.ToString());
        await cmd.ExecuteNonQueryAsync(ct);

        using var clearPrimary = conn.CreateCommand();
        clearPrimary.CommandText = "UPDATE Users SET OrganizationId = NULL WHERE Id = $uid AND OrganizationId = $cid";
        clearPrimary.Parameters.AddWithValue("$uid", userId.ToString());
        clearPrimary.Parameters.AddWithValue("$cid", clubId.ToString());
        await clearPrimary.ExecuteNonQueryAsync(ct);
    }

    public async Task<IReadOnlyList<Guid>> GetUserClubIdsAsync(Guid userId, CancellationToken ct = default)
    {
        using var conn = _factory.Create();
        await conn.OpenAsync(ct);
        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            SELECT ClubId FROM UserClubs WHERE UserId = $uid
            UNION
            SELECT OrganizationId AS ClubId FROM Users WHERE Id = $uid AND OrganizationId IS NOT NULL";
        cmd.Parameters.AddWithValue("$uid", userId.ToString());
        using var reader = await cmd.ExecuteReaderAsync(ct);
        var ids = new List<Guid>();
        while (await reader.ReadAsync(ct))
        {
            if (!reader.IsDBNull(0) && Guid.TryParse(reader.GetString(0), out var clubId))
            {
                ids.Add(clubId);
            }
        }

        return ids;
    }

    private static async Task AssignClubInternalAsync(SqliteConnection conn, Guid userId, Guid clubId, bool isPrimary, CancellationToken ct)
    {
        if (isPrimary)
        {
            using var resetCmd = conn.CreateCommand();
            resetCmd.CommandText = "UPDATE UserClubs SET IsPrimary = 0 WHERE UserId = $uid";
            resetCmd.Parameters.AddWithValue("$uid", userId.ToString());
            await resetCmd.ExecuteNonQueryAsync(ct);
        }

        using var cmd = conn.CreateCommand();
        cmd.CommandText = @"
            INSERT INTO UserClubs (UserId, ClubId, IsPrimary, AssignedAt)
            VALUES ($uid, $cid, $primary, $at)
            ON CONFLICT(UserId, ClubId) DO UPDATE SET IsPrimary = excluded.IsPrimary";
        cmd.Parameters.AddWithValue("$uid", userId.ToString());
        cmd.Parameters.AddWithValue("$cid", clubId.ToString());
        cmd.Parameters.AddWithValue("$primary", isPrimary ? 1 : 0);
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        await cmd.ExecuteNonQueryAsync(ct);
    }

    private static User Map(SqliteDataReader r)
    {
        int statusOrdinal = r.GetOrdinal("Status");
        int isActiveOrdinal = r.GetOrdinal("IsActive");
        var status = !r.IsDBNull(statusOrdinal)
            ? (AccountStatus)r.GetInt32(statusOrdinal)
            : (r.GetInt32(isActiveOrdinal) == 1 ? AccountStatus.Active : AccountStatus.Suspended);

        return new User
        {
            Id = Guid.Parse(r.GetString(r.GetOrdinal("Id"))),
            OrganizationId = r.IsDBNull(r.GetOrdinal("OrganizationId")) ? null
                : Guid.Parse(r.GetString(r.GetOrdinal("OrganizationId"))),
            LinkedPlayerId = r.IsDBNull(r.GetOrdinal("LinkedPlayerId")) ? null
                : Guid.Parse(r.GetString(r.GetOrdinal("LinkedPlayerId"))),
            FullName = r.GetString(r.GetOrdinal("FullName")),
            Email = r.GetString(r.GetOrdinal("Email")),
            PasswordHash = r.IsDBNull(r.GetOrdinal("PasswordHash")) ? string.Empty : r.GetString(r.GetOrdinal("PasswordHash")),
            PhotoPath = r.IsDBNull(r.GetOrdinal("PhotoPath")) ? null : r.GetString(r.GetOrdinal("PhotoPath")),
            PhotoUpdatedAt = r.IsDBNull(r.GetOrdinal("PhotoUpdatedAt")) ? null
                : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("PhotoUpdatedAt"))),
            Role = (UserRole)r.GetInt32(r.GetOrdinal("Role")),
            Status = status,
            CreatedAt = r.IsDBNull(r.GetOrdinal("CreatedAt")) ? DateTimeOffset.UtcNow
                : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("CreatedAt"))),
            LastLoginAt = r.IsDBNull(r.GetOrdinal("LastLoginAt")) ? null
                : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("LastLoginAt"))),
            EmailVerifiedAt = r.IsDBNull(r.GetOrdinal("EmailVerifiedAt")) ? null
                : DateTimeOffset.Parse(r.GetString(r.GetOrdinal("EmailVerifiedAt")))
        };
    }
}
