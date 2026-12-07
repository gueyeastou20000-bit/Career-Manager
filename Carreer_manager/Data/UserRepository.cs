using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class UserRepository
{
    private readonly DatabaseConnectionFactory _factory;
    public UserRepository(DatabaseConnectionFactory factory) => _factory = factory;

    public async Task<bool> EmailExistsAsync(string email, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT COUNT(1) FROM Users WHERE Email=$email COLLATE NOCASE"; cmd.Parameters.AddWithValue("$email", email.Trim()); return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct)) > 0;
    }

    public async Task AddAsync(User user, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT INTO Users(Id,OrganizationId,LinkedPlayerId,FullName,Email,PasswordHash,PhotoPath,PhotoUpdatedAt,Role,M3Role,Status,IsActive,CreatedAt,LastLoginAt,EmailVerifiedAt) VALUES($id,$org,$player,$name,$email,$pwd,$photo,$photoAt,$role,$m3role,$status,$active,$created,$last,$verified)";
        cmd.Parameters.AddWithValue("$id", user.Id.ToString("D")); cmd.Parameters.AddWithValue("$org", (object?)user.OrganizationId?.ToString("D") ?? DBNull.Value); cmd.Parameters.AddWithValue("$player", (object?)user.LinkedPlayerId?.ToString("D") ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$name", user.FullName); cmd.Parameters.AddWithValue("$email", user.Email.Trim().ToLowerInvariant()); cmd.Parameters.AddWithValue("$pwd", user.PasswordHash); cmd.Parameters.AddWithValue("$photo", (object?)user.PhotoPath ?? DBNull.Value); cmd.Parameters.AddWithValue("$photoAt", (object?)user.PhotoUpdatedAt?.ToString("O") ?? DBNull.Value);
        if (!Enum.IsDefined(typeof(UserRole), user.Role)) throw new InvalidDataException("Rôle M3 inconnu.");
        cmd.Parameters.AddWithValue("$role", user.LegacyRole.HasValue ? (int)user.LegacyRole.Value : LegacyStorageValue(user.Role)); cmd.Parameters.AddWithValue("$m3role", (int)user.Role); cmd.Parameters.AddWithValue("$status", (int)user.Status); cmd.Parameters.AddWithValue("$active", user.IsActive ? 1 : 0); cmd.Parameters.AddWithValue("$created", user.CreatedAt.ToString("O")); cmd.Parameters.AddWithValue("$last", (object?)user.LastLoginAt?.ToString("O") ?? DBNull.Value); cmd.Parameters.AddWithValue("$verified", (object?)user.EmailVerifiedAt?.ToString("O") ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct);
        if (user.OrganizationId is Guid clubId) await AssignClubAsync(user.Id, clubId, true, ct);
    }

    public async Task<User?> FindByEmailAsync(string email, CancellationToken ct = default) => await FindAsync("Email=$value COLLATE NOCASE", email.Trim(), ct);
    public async Task<User?> FindByIdAsync(Guid id, CancellationToken ct = default) => await FindAsync("Id=$value", id.ToString("D"), ct);

    private async Task<User?> FindAsync(string predicate, string value, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = $"SELECT * FROM Users WHERE {predicate} LIMIT 1"; cmd.Parameters.AddWithValue("$value", value);
        using var r = await cmd.ExecuteReaderAsync(ct); return await r.ReadAsync(ct) ? Map(r) : null;
    }

    public async Task<IReadOnlyList<User>> GetAllAsync(CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT * FROM Users ORDER BY CreatedAt DESC, FullName ASC"; using var r = await cmd.ExecuteReaderAsync(ct); var list = new List<User>(); while (await r.ReadAsync(ct)) list.Add(Map(r)); return list;
    }

    public async Task UpdateLastLoginAsync(Guid id, CancellationToken ct = default) { await UpdateAsync("UPDATE Users SET LastLoginAt=$value WHERE Id=$id", id, DateTimeOffset.UtcNow.ToString("O"), ct); }
    public async Task UpdatePasswordHashAsync(Guid id, string hash, CancellationToken ct = default) { await UpdateAsync("UPDATE Users SET PasswordHash=$value WHERE Id=$id", id, hash, ct); }
    public async Task UpdateFullNameAsync(Guid id, string fullName, CancellationToken ct = default)
    {
        string normalized = (fullName ?? string.Empty).Trim();
        if (id == Guid.Empty || normalized.Length is < 2 or > 100)
            throw new ArgumentException("Le nom doit contenir entre 2 et 100 caractères.", nameof(fullName));
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE Users SET FullName=$name WHERE Id=$id";
        cmd.Parameters.AddWithValue("$name", normalized);
        cmd.Parameters.AddWithValue("$id", id.ToString("D"));
        if (await cmd.ExecuteNonQueryAsync(ct) == 0)
            throw new KeyNotFoundException("Utilisateur introuvable.");
    }
    public async Task UpdateStatusAsync(Guid id, AccountStatus status, CancellationToken ct = default) { await UpdateAsync("UPDATE Users SET Status=$value,IsActive=$active WHERE Id=$id", id, (int)status, ct, ("$active", status == AccountStatus.Active ? 1 : 0)); }

    private async Task UpdateAsync(string sql, Guid id, object value, CancellationToken ct, params (string, object)[] extra)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; cmd.Parameters.AddWithValue("$value", value); cmd.Parameters.AddWithValue("$id", id.ToString("D")); foreach (var p in extra) cmd.Parameters.AddWithValue(p.Item1, p.Item2); await cmd.ExecuteNonQueryAsync(ct);
    }

    public async Task AssignClubAsync(Guid userId, Guid clubId, bool primary, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = "INSERT INTO UserClubs(UserId,ClubId,IsPrimary,AssignedAt) VALUES($u,$c,$p,$at) ON CONFLICT(UserId,ClubId) DO UPDATE SET IsPrimary=excluded.IsPrimary"; cmd.Parameters.AddWithValue("$u", userId.ToString("D")); cmd.Parameters.AddWithValue("$c", clubId.ToString("D")); cmd.Parameters.AddWithValue("$p", primary ? 1 : 0); cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O")); await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <summary>Adds a membership only when absent; existing club permissions are preserved.</summary>
    public async Task<bool> EnsureClubMembershipAsync(Guid userId, Guid clubId, bool primary, CancellationToken ct = default)
    {
        if (userId == Guid.Empty || clubId == Guid.Empty)
            throw new ArgumentException("Les identifiants utilisateur et club doivent être valides.");

        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "INSERT OR IGNORE INTO UserClubs(UserId,ClubId,IsPrimary,AssignedAt) VALUES($u,$c,$p,$at)";
        cmd.Parameters.AddWithValue("$u", userId.ToString("D"));
        cmd.Parameters.AddWithValue("$c", clubId.ToString("D"));
        cmd.Parameters.AddWithValue("$p", primary ? 1 : 0);
        cmd.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O"));
        return await cmd.ExecuteNonQueryAsync(ct) == 1;
    }

    /// <summary>Links a player account only if it is currently unlinked or already linked to this player.</summary>
    public async Task EnsureLinkedPlayerAsync(Guid userId, Guid playerId, CancellationToken ct = default)
    {
        if (userId == Guid.Empty || playerId == Guid.Empty)
            throw new ArgumentException("Les identifiants utilisateur et joueur doivent être valides.");

        using var c = _factory.CreateOpenConnection();
        using var transaction = c.BeginTransaction();
        using var read = c.CreateCommand();
        read.Transaction = transaction;
        read.CommandText = "SELECT LinkedPlayerId FROM Users WHERE Id=$id";
        read.Parameters.AddWithValue("$id", userId.ToString("D"));
        object? stored = await read.ExecuteScalarAsync(ct);
        if (stored is null)
            throw new KeyNotFoundException("Le compte de démonstration est introuvable.");

        if (stored is not DBNull)
        {
            string linkedValue = Convert.ToString(stored, System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            if (!Guid.TryParse(linkedValue, out Guid currentPlayerId) || currentPlayerId != playerId)
                throw new InvalidOperationException("Le compte joueur est déjà associé à un autre joueur; association conservée.");
            transaction.Commit();
            return;
        }

        using var update = c.CreateCommand();
        update.Transaction = transaction;
        update.CommandText = "UPDATE Users SET LinkedPlayerId=$player WHERE Id=$user AND LinkedPlayerId IS NULL";
        update.Parameters.AddWithValue("$player", playerId.ToString("D"));
        update.Parameters.AddWithValue("$user", userId.ToString("D"));
        if (await update.ExecuteNonQueryAsync(ct) != 1)
            throw new InvalidOperationException("L'association au joueur n'a pas pu être enregistrée.");
        transaction.Commit();
    }

    public async Task<IReadOnlyList<Guid>> GetUserClubIdsAsync(Guid userId, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT ClubId FROM UserClubs WHERE UserId=$u"; cmd.Parameters.AddWithValue("$u", userId.ToString("D")); using var r = await cmd.ExecuteReaderAsync(ct); var ids = new List<Guid>(); while (await r.ReadAsync(ct) && Guid.TryParse(r.GetString(0), out var id)) ids.Add(id); return ids;
    }

    public Guid? GetPrimaryClubId(Guid userId)
    {
        if (userId == Guid.Empty) return null;
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT ClubId FROM UserClubs WHERE UserId=$u AND IsPrimary=1 LIMIT 1";
        cmd.Parameters.AddWithValue("$u", userId.ToString("D"));
        object? value = cmd.ExecuteScalar();
        return value is string stored && Guid.TryParse(stored, out Guid clubId) ? clubId : null;
    }

    public User? FindById(Guid id)
    {
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT * FROM Users WHERE Id=$value LIMIT 1";
        cmd.Parameters.AddWithValue("$value", id.ToString("D"));
        using var r = cmd.ExecuteReader();
        return r.Read() ? Map(r) : null;
    }

    public IReadOnlyList<Guid> GetUserClubIds(Guid userId)
    {
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT ClubId FROM UserClubs WHERE UserId=$u";
        cmd.Parameters.AddWithValue("$u", userId.ToString("D"));
        using var r = cmd.ExecuteReader();
        var ids = new List<Guid>();
        while (r.Read() && Guid.TryParse(r.GetString(0), out var id)) ids.Add(id);
        return ids;
    }

    private static User Map(SqliteDataReader r)
    {
        static T? OptionalReference<T>(SqliteDataReader x, string name, Func<string, T> parse) where T : class
        {
            int ordinal = x.GetOrdinal(name);
            return x.IsDBNull(ordinal) ? null : parse(x.GetString(ordinal));
        }

        static T? OptionalValue<T>(SqliteDataReader x, string name, Func<string, T> parse) where T : struct
        {
            int ordinal = x.GetOrdinal(name);
            return x.IsDBNull(ordinal) ? null : parse(x.GetString(ordinal));
        }

        int legacyRole = r.GetInt32(r.GetOrdinal("Role"));
        int m3Ordinal = r.GetOrdinal("M3Role");
        UserRole role;
        Carreer_manager.Enums.UserRole? legacy = null;
        UserRole? canonical = null;
        if (!r.IsDBNull(m3Ordinal))
        {
            int stored = r.GetInt32(m3Ordinal);
            if (!Enum.IsDefined(typeof(UserRole), stored)) throw new InvalidDataException("Rôle M3 invalide en base.");
            role = (UserRole)stored;
            legacy = TryMapLegacy(role);
            canonical = role;
        }
        else
        {
            legacy = MapLegacyStoredValue(legacyRole);
            role = MapLegacyToCanonical(legacy.Value);
        }
        int statusValue = r.GetInt32(r.GetOrdinal("Status"));
        if (!Enum.IsDefined(typeof(AccountStatus), statusValue)) throw new InvalidDataException("Statut de compte invalide en base.");
        return new User
        {
            Id = Guid.Parse(r.GetString(r.GetOrdinal("Id"))),
            OrganizationId = OptionalValue(r, "OrganizationId", Guid.Parse),
            LinkedPlayerId = OptionalValue(r, "LinkedPlayerId", Guid.Parse),
            FullName = r.GetString(r.GetOrdinal("FullName")),
            Email = r.GetString(r.GetOrdinal("Email")),
            PasswordHash = r.GetString(r.GetOrdinal("PasswordHash")),
            PhotoPath = OptionalReference(r, "PhotoPath", s => s),
            PhotoUpdatedAt = OptionalValue(r, "PhotoUpdatedAt", s => DateTimeOffset.Parse(s)),
            Role = role,
            CanonicalRole = canonical,
            LegacyRole = legacy,
            Status = (AccountStatus)statusValue,
            CreatedAt = DateTimeOffset.Parse(r.GetString(r.GetOrdinal("CreatedAt"))),
            LastLoginAt = OptionalValue(r, "LastLoginAt", s => DateTimeOffset.Parse(s)),
            EmailVerifiedAt = OptionalValue(r, "EmailVerifiedAt", s => DateTimeOffset.Parse(s))
        };
    }

    public async Task<bool> ClubExistsAsync(Guid clubId, CancellationToken ct = default)
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = "SELECT COUNT(1) FROM Clubs WHERE Id=$id"; cmd.Parameters.AddWithValue("$id", clubId.ToString("D")); return Convert.ToInt64(await cmd.ExecuteScalarAsync(ct)) == 1;
    }

    private static int LegacyStorageValue(UserRole role) => role switch
    {
        UserRole.Scout => 0, UserRole.VideoAnalyst => 1, UserRole.Manager => 2,
        UserRole.Player => 3, UserRole.DataModerator => 4, UserRole.SystemAdmin => 5,
        UserRole.Analyst or UserRole.Admin => -1,
        _ => throw new InvalidDataException("Rôle M3 inconnu.")
    };

    private static Carreer_manager.Enums.UserRole? TryMapLegacy(UserRole role) => role switch
    {
        UserRole.Scout => Carreer_manager.Enums.UserRole.Scout,
        UserRole.VideoAnalyst => Carreer_manager.Enums.UserRole.VideoAnalyst,
        UserRole.Manager => Carreer_manager.Enums.UserRole.Manager,
        UserRole.Player => Carreer_manager.Enums.UserRole.Player,
        UserRole.DataModerator => Carreer_manager.Enums.UserRole.DataModerator,
        UserRole.SystemAdmin => Carreer_manager.Enums.UserRole.SystemAdmin,
        _ => null
    };

    private static Carreer_manager.Enums.UserRole MapLegacyStoredValue(int value) => value switch
    {
        0 => Carreer_manager.Enums.UserRole.Scout, 1 => Carreer_manager.Enums.UserRole.VideoAnalyst,
        2 => Carreer_manager.Enums.UserRole.Manager, 3 => Carreer_manager.Enums.UserRole.Player,
        4 => Carreer_manager.Enums.UserRole.DataModerator, 5 => Carreer_manager.Enums.UserRole.SystemAdmin,
        _ => throw new InvalidDataException("Rôle legacy invalide en base.")
    };

    private static UserRole MapLegacyToCanonical(Carreer_manager.Enums.UserRole role) => role switch
    {
        Carreer_manager.Enums.UserRole.Scout => UserRole.Scout,
        Carreer_manager.Enums.UserRole.VideoAnalyst => UserRole.VideoAnalyst,
        Carreer_manager.Enums.UserRole.Manager => UserRole.Manager,
        Carreer_manager.Enums.UserRole.Player => UserRole.Player,
        Carreer_manager.Enums.UserRole.DataModerator => UserRole.DataModerator,
        Carreer_manager.Enums.UserRole.SystemAdmin => UserRole.SystemAdmin,
        _ => throw new InvalidDataException("Rôle legacy inconnu.")
    };
}
