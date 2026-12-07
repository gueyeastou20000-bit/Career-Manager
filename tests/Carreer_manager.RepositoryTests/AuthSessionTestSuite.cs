using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Data.Migrations;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.RepositoryTests;

internal static class AuthSessionTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        check("[Auth] migration v4 est additive sur une base M4 v3", () =>
        {
            var path = Path.Combine(Path.GetTempPath(), $"cm_v2_{Guid.NewGuid():N}.db");
            try
            {
                var factory = new DatabaseConnectionFactory(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
                using var connection = factory.CreateOpenConnection();
                new DatabaseMigrator(new IDatabaseMigration[] { new InitialSchemaMigration(), new AddUserSettingsMigration(), new MatchPerformanceSchemaMigration() }).ApplyPendingMigrations(connection);
                new DatabaseMigrator(new IDatabaseMigration[] { new InitialSchemaMigration(), new AddUserSettingsMigration(), new MatchPerformanceSchemaMigration(), new AuthSessionSchemaMigration() }).ApplyPendingMigrations(connection);
                using var command = connection.CreateCommand(); command.CommandText = "PRAGMA user_version";
                True(Convert.ToInt32(command.ExecuteScalar()) == 4, "La base v3 n'a pas été portée en v4.");
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                foreach (var file in new[] { path, path + "-wal", path + "-shm" }) if (File.Exists(file)) File.Delete(file);
            }
        });
        check("[Auth] migration v4 conserve les tables M4 et crée les tables session", () =>
        {
            var path = Path.Combine(Path.GetTempPath(), $"cm_auth_v3_{Guid.NewGuid():N}.db");
            try
            {
                var factory = new DatabaseConnectionFactory(
                    new SqliteConnectionStringBuilder { DataSource = path }.ToString());
                using var connection = factory.CreateOpenConnection();
                var v3Migrator = new DatabaseMigrator(new IDatabaseMigration[]
                {
                    new InitialSchemaMigration(),
                    new AddUserSettingsMigration(),
                    new MatchPerformanceSchemaMigration(),
                    new AuthSessionSchemaMigration()
                });

                int appliedVersion = v3Migrator.ApplyPendingMigrations(connection);
                using var versionCommand = connection.CreateCommand();
                versionCommand.CommandText = "PRAGMA user_version";
                long storedVersion = Convert.ToInt64(versionCommand.ExecuteScalar());

                bool TableExists(string tableName)
                {
                    using var command = connection.CreateCommand();
                    command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$name";
                    command.Parameters.AddWithValue("$name", tableName);
                    return Convert.ToInt64(command.ExecuteScalar()) == 1;
                }

                True(appliedVersion == 4 && storedVersion == 4,
                    "La séquence historique 1–3 n'a pas enregistré la version 4.");
                True(TableExists("Matches") && TableExists("UserSessions") && TableExists("UserClubs"),
                    "La migration v4 n'a pas conservé M4 ou créé les tables de session.");
                True(!TableExists("PlayerMedia"),
                    "Le schéma de test v3 a appliqué une migration ultérieure.");
            }
            finally
            {
                SqliteConnection.ClearAllPools();
                foreach (var file in new[] { path, path + "-wal", path + "-shm" })
                    if (File.Exists(file)) File.Delete(file);
            }
        });
        check("[Auth] connexion valide et LastLoginAt", () =>
        {
            using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); var result = env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult();
            True(result.Success && result.Session is not null && env.Session.IsAuthenticated, "Connexion valide refusée."); True(env.Users.FindByIdAsync(user.Id).GetAwaiter().GetResult()!.LastLoginAt is not null, "LastLoginAt absent.");
        });
        check("[Users] les champs optionnels NULL restent NULL après round-trip", () =>
        {
            using var env = EnvironmentFixture.Create();
            var user = new User
            {
                FullName = "Utilisateur sans rattachement",
                Email = $"nullable_{Guid.NewGuid():N}@test.local",
                PasswordHash = "hash-test",
                Role = UserRole.Player,
                Status = AccountStatus.PendingValidation
            };
            env.Users.AddAsync(user).GetAwaiter().GetResult();
            var saved = env.Users.FindByIdAsync(user.Id).GetAwaiter().GetResult()!;
            True(saved.OrganizationId is null && saved.LinkedPlayerId is null && saved.PhotoPath is null
                && saved.PhotoUpdatedAt is null && saved.LastLoginAt is null && saved.EmailVerifiedAt is null,
                "Un champ optionnel NULL a été lu comme une valeur présente.");
        });
        check("[Auth] mot de passe invalide refusé", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); var result = env.Auth.LoginAsync(user.Email, "Wrong1234").GetAwaiter().GetResult(); True(!result.Success && result.ErrorCode == AuthService.ErrInvalidCreds, "Mauvais mot de passe accepté."); });
        check("[Auth] compte PendingValidation refusé", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.PendingValidation); var result = env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); True(!result.Success && result.ErrorCode == AuthService.ErrAccountPending, "Compte en attente accepté."); });
        check("[Auth] compte Suspended refusé", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Suspended); var result = env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); True(!result.Success && result.ErrorCode == AuthService.ErrAccountSuspended, "Compte suspendu accepté."); });
        check("[Session] création et validation persistées", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); var result = env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); True(result.Success && env.Session.ValidateCurrentSessionAsync().GetAwaiter().GetResult(), "Session invalide après création."); True(env.Sessions.GetByUserAsync(user.Id).GetAwaiter().GetResult().Count == 1, "Session non persistée."); });
        check("[Session] renouvellement prolonge l'expiration", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); var before = env.Session.CurrentSession!.ExpiresAt; var after = env.Session.RenewSessionAsync().GetAwaiter().GetResult(); True(after is not null && after.ExpiresAt > before, "Renouvellement sans effet."); });
        check("[Session] révocation invalide la session courante", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); var id = env.Session.CurrentSession!.SessionId; True(env.Session.RevokeSessionAsync(id).GetAwaiter().GetResult() && !env.Session.IsAuthenticated, "Révocation non appliquée."); });
        check("[Session] déconnexion révoque et efface l'identité", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); env.Auth.LogoutAsync().GetAwaiter().GetResult(); True(!env.Session.IsAuthenticated && env.Session.CurrentUser is null, "Déconnexion incomplète."); });
        check("[Session] expiration efface la session", () => { using var env = EnvironmentFixture.Create(TimeSpan.FromMilliseconds(30)); var user = env.CreateUser(AccountStatus.Active); env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); Thread.Sleep(80); True(!env.Session.ValidateCurrentSessionAsync().GetAwaiter().GetResult() && !env.Session.IsAuthenticated, "Session expirée encore valide."); });
        check("[Auth] rôle canonique M3 conservé explicitement", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active, UserRole.Admin); var result = env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); True(result.User?.Role == UserRole.Admin, "Rôle M3 incorrect."); });
        check("[Auth] inscription ne peut pas attribuer un rôle privilégié", () => { using var env = EnvironmentFixture.Create(); var result = env.Auth.RegisterAsync(new RegisterRequest("privileged@test.local", "Password123", "Password123", "Privileged", UserRole.Admin)).GetAwaiter().GetResult(); True(!result.Success && result.ErrorCode == AuthService.ErrRoleNotAllowed, "Rôle privilégié accepté à l'inscription."); });
        check("[Auth] rôle inconnu refusé à l'inscription", () => { using var env = EnvironmentFixture.Create(); var result = env.Auth.RegisterAsync(new RegisterRequest("unknown@test.local", "Password123", "Password123", "Unknown", (UserRole)99)).GetAwaiter().GetResult(); True(!result.Success && result.ErrorCode == AuthService.ErrRoleNotAllowed, "Rôle inconnu accepté."); });
        check("[Auth] nom trop court ou trop long refusé", () => { using var env = EnvironmentFixture.Create(); var shortResult = env.Auth.RegisterAsync(new RegisterRequest("short@test.local", "Password123", "Password123", "A")).GetAwaiter().GetResult(); var longResult = env.Auth.RegisterAsync(new RegisterRequest("long@test.local", "Password123", "Password123", new string('x', 101))).GetAwaiter().GetResult(); True(shortResult.ErrorCode == AuthService.ErrInvalidName && longResult.ErrorCode == AuthService.ErrInvalidName, "Longueur de nom non contrôlée."); });
        check("[Auth] politique de mot de passe et confirmation respectées", () =>
        {
            using var env = EnvironmentFixture.Create();
            var weak = env.Auth.RegisterAsync(new RegisterRequest("weak@test.local", "password", "password", "Weak")).GetAwaiter().GetResult();
            var noDigit = env.Auth.RegisterAsync(new RegisterRequest("nodigit@test.local", "Password", "Password", "No Digit")).GetAwaiter().GetResult();
            var mismatch = env.Auth.RegisterAsync(new RegisterRequest("mismatch@test.local", "Password123", "Password124", "Mismatch")).GetAwaiter().GetResult();
            True(weak.ErrorCode == AuthService.ErrPasswordWeak && noDigit.ErrorCode == AuthService.ErrPasswordWeak && mismatch.ErrorCode == AuthService.ErrPasswordMismatch, "Validation du mot de passe incohérente.");
        });
        check("[Auth] inscription valide reste en attente sans ouvrir de session", () =>
        {
            using var env = EnvironmentFixture.Create();
            var result = env.Auth.RegisterAsync(new RegisterRequest("new@test.local", "Password123", "Password123", "New User", UserRole.Player)).GetAwaiter().GetResult();
            var login = env.Auth.LoginAsync("new@test.local", "Password123").GetAwaiter().GetResult();
            True(result.Success && result.User?.Status == AccountStatus.PendingValidation && result.Session is null && !login.Success && login.ErrorCode == AuthService.ErrAccountPending, "Cycle PendingValidation incorrect.");
        });
        check("[Auth] email invalide et email déjà utilisé sont refusés", () =>
        {
            using var env = EnvironmentFixture.Create();
            var invalid = env.Auth.RegisterAsync(new RegisterRequest("not-an-email", "Password123", "Password123", "Invalid Email")).GetAwaiter().GetResult();
            var first = env.Auth.RegisterAsync(new RegisterRequest("duplicate@test.local", "Password123", "Password123", "First User")).GetAwaiter().GetResult();
            var duplicate = env.Auth.RegisterAsync(new RegisterRequest("DUPLICATE@test.local", "Password123", "Password123", "Second User")).GetAwaiter().GetResult();
            True(invalid.ErrorCode == AuthService.ErrInvalidEmail && first.Success && duplicate.ErrorCode == AuthService.ErrEmailExists, "Validation email incohérente.");
        });
        check("[Auth] hash BCrypt malformé reste un refus contrôlé", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); env.Execute("UPDATE Users SET PasswordHash='not-a-bcrypt-hash' WHERE Id=$id", ("$id", user.Id.ToString("D"))); var result = env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); True(!result.Success && result.ErrorCode == AuthService.ErrInvalidCreds, "Hash malformé non traité comme un refus."); });
        check("[Roles] M3Role invalide échoue fermé", () => { using var env = EnvironmentFixture.Create(); var id = Guid.NewGuid(); env.Execute("INSERT INTO Users(Id,FullName,Email,Role,M3Role,Status,IsActive,CreatedAt,PasswordHash) VALUES($id,'Invalid','invalid@test.local',0,99,1,1,$created,'')", ("$id", id.ToString("D")), ("$created", DateTimeOffset.UtcNow.ToString("O"))); bool rejected = false; try { _ = env.Users.FindByIdAsync(id).GetAwaiter().GetResult(); } catch (InvalidDataException) { rejected = true; } True(rejected, "M3Role invalide accepté."); });
        check("[Roles] ligne legacy sans M3Role conserve son rôle historique", () => { using var env = EnvironmentFixture.Create(); var id = Guid.NewGuid(); env.Execute("INSERT INTO Users(Id,FullName,Email,Role,M3Role,Status,IsActive,CreatedAt,PasswordHash) VALUES($id,'Legacy','legacy@test.local',0,NULL,1,1,$created,'')", ("$id", id.ToString("D")), ("$created", DateTimeOffset.UtcNow.ToString("O"))); var user = env.Users.FindByIdAsync(id).GetAwaiter().GetResult()!; True(user.LegacyRole == Carreer_manager.Enums.UserRole.Scout && user.Role == UserRole.Scout && user.CanonicalRole is null, "Mapping legacy incorrect."); });
        check("[Auth] compte historique sans M3Role ne peut pas s'authentifier", () => { using var env = EnvironmentFixture.Create(); var id = Guid.NewGuid(); var hash = new BcryptPasswordHasher().Hash("Password123"); env.Execute("INSERT INTO Users(Id,FullName,Email,Role,M3Role,Status,IsActive,CreatedAt,PasswordHash) VALUES($id,'Legacy Auth','legacy_auth@test.local',0,NULL,1,1,$created,$hash)", ("$id", id.ToString("D")), ("$created", DateTimeOffset.UtcNow.ToString("O")), ("$hash", hash)); var result = env.Auth.LoginAsync("legacy_auth@test.local", "Password123").GetAwaiter().GetResult(); True(!result.Success && result.ErrorCode == AuthService.ErrInvalidCreds && !env.Session.IsAuthenticated, "Compte historique authentifié sans M3Role."); });
        check("[Roles] Role legacy et M3Role canonique ne se collisionnent pas", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active, UserRole.Admin); var rawRole = Convert.ToInt32(env.Scalar("SELECT Role FROM Users WHERE Id='" + user.Id.ToString("D") + "'")); var rawM3 = Convert.ToInt32(env.Scalar("SELECT M3Role FROM Users WHERE Id='" + user.Id.ToString("D") + "'")); True(rawRole == -1 && rawM3 == (int)UserRole.Admin, "Colonnes de rôle collisionnées."); });
        check("[Session] compte suspendu refusé même avec UserDto actif", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); env.Users.UpdateStatusAsync(user.Id, AccountStatus.Suspended).GetAwaiter().GetResult(); bool rejected = false; try { env.Session.StartSessionAsync(AuthService.ToDto(user)).GetAwaiter().GetResult(); } catch (UnauthorizedAccessException) { rejected = true; } True(rejected, "Session ouverte pour un compte suspendu."); });
        check("[Session] une session étrangère ne peut pas être révoquée", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); var otherUser = env.CreateUser(AccountStatus.Active); env.Auth.LoginAsync(user.Email, "Password123").GetAwaiter().GetResult(); var other = new UserSession { UserId = otherUser.Id, SessionToken = "other", CreatedAt = DateTimeOffset.UtcNow, LastActivityAt = DateTimeOffset.UtcNow, ExpiresAt = DateTimeOffset.UtcNow.AddHours(1), DeviceName = "test" }; env.Sessions.AddAsync(other).GetAwaiter().GetResult(); True(!env.Session.RevokeSessionAsync(other.Id).GetAwaiter().GetResult(), "Session étrangère révoquée."); });
        check("[Auth] changement de mot de passe sans session refusé", () => { using var env = EnvironmentFixture.Create(); var user = env.CreateUser(AccountStatus.Active); var result = env.Auth.ChangePasswordAsync(user.Id, "Password123", "NewPassword123", "NewPassword123").GetAwaiter().GetResult(); True(!result.Success && result.ErrorCode == AuthService.ErrNotAuthenticated, "Changement sans session accepté."); });
    }

    private static void True(bool value, string message) { if (!value) throw new Exception(message); }

    private sealed class EnvironmentFixture : IDisposable
    {
        private readonly string _path;
        public DatabaseInitializer Database { get; }
        public DatabaseConnectionFactory Factory { get; }
        public UserRepository Users { get; }
        public SessionRepository Sessions { get; }
        public SessionService Session { get; }
        public AuthService Auth { get; }
        private EnvironmentFixture(TimeSpan? lifetime)
        {
            _path = Path.Combine(Path.GetTempPath(), $"cm_auth_{Guid.NewGuid():N}.db"); Database = new DatabaseInitializer(_path); Database.Initialize(); Factory = new DatabaseConnectionFactory(Database.ConnectionString); Users = new UserRepository(Factory); Sessions = new SessionRepository(Factory); Session = new SessionService(Sessions, Users, lifetime); Auth = new AuthService(Users, new BcryptPasswordHasher(), Session);
        }
        public static EnvironmentFixture Create(TimeSpan? lifetime = null) => new(lifetime);
        public User CreateUser(AccountStatus status, UserRole role = UserRole.Scout) { var u = new User { FullName = "Auth Test", Email = $"auth_{Guid.NewGuid():N}@test.local", PasswordHash = new BcryptPasswordHasher().Hash("Password123"), Role = role, Status = status, EmailVerifiedAt = status == AccountStatus.Active ? DateTimeOffset.UtcNow : null }; Users.AddAsync(u).GetAwaiter().GetResult(); return u; }
        public object? Scalar(string sql) { using var c = Factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; return cmd.ExecuteScalar(); }
        public void Execute(string sql, params (string Name, object Value)[] parameters) { using var c = Factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = sql; foreach (var p in parameters) cmd.Parameters.AddWithValue(p.Name, p.Value); cmd.ExecuteNonQuery(); }
        public bool TableExists(string table) => Convert.ToInt64(Scalar($"SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='{table}'")) == 1;
        public void Dispose() { Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools(); foreach (var p in new[] { _path, _path + "-wal", _path + "-shm" }) if (File.Exists(p)) File.Delete(p); }
    }
}
