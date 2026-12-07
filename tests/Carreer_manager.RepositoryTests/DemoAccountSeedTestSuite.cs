using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Development;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.RepositoryTests;

internal static class DemoAccountSeedTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        check("[Seed démo] neuf comptes canoniques actifs, hashés et authentifiables", CreatesAndAuthenticatesAllRoles);
        check("[Seed démo] réexécution idempotente sans doublons", IsIdempotent);
        check("[Seed démo] mot de passe absent ou faible refusé avant création SQLite", RejectsMissingOrWeakPasswordBeforeDatabaseCreation);
        check("[Seed démo] une adresse existante différente n’est jamais écrasée", PreservesConflictingAccount);
        check("[Seed démo] seules les associations UserClubs donnent des identifiants de club", OrganizationIsNotAClubMembership);
        check("[Seed démo] la page Players utilise le périmètre de service", PlayersPageUsesServiceScope);
    }

    private static void CreatesAndAuthenticatesAllRoles()
    {
        using var environment = new SeedTestDatabase();
        string password = NewTestPassword();
        string? previous = Environment.GetEnvironmentVariable("CAREER_MANAGER_DEMO_PASSWORD");
        DemoAccountSeedReport result;
        try
        {
            Environment.SetEnvironmentVariable("CAREER_MANAGER_DEMO_PASSWORD", password);
            result = new DemoAccountSeedRunner().RunFromEnvironmentAsync(environment.Database).GetAwaiter().GetResult();
        }
        finally
        {
            Environment.SetEnvironmentVariable("CAREER_MANAGER_DEMO_PASSWORD", previous);
        }
        Assert(result.Created == 9 && result.AlreadyPresent == 0, "Le premier seed n'a pas créé exactement neuf comptes.");

        var users = new UserRepository(environment.Factory);
        var hasher = new BcryptPasswordHasher();
        var sessionRepository = new SessionRepository(environment.Factory);
        var sessions = new SessionService(sessionRepository, users);
        var auth = new AuthService(users, hasher, sessions);

        AuthResult wrongPassword = auth.LoginAsync(DemoAccountSeedRunner.Accounts[0].Email, NewTestPassword())
            .GetAwaiter().GetResult();
        Assert(!wrongPassword.Success && wrongPassword.ErrorCode == AuthService.ErrInvalidCreds,
            "Un mauvais mot de passe a été accepté.");

        foreach (DemoAccountDefinition definition in DemoAccountSeedRunner.Accounts)
        {
            User? user = users.FindByEmailAsync(definition.Email).GetAwaiter().GetResult();
            Assert(user is not null, $"Compte absent : {definition.Email}.");
            Assert(user!.Role == definition.Role && user.CanonicalRole == definition.Role,
                $"Le rôle canonique M3 est incorrect pour {definition.Email}.");
            Assert(user.Status == AccountStatus.Active, $"Le compte {definition.Email} n'est pas actif.");
            Assert(hasher.Verify(password, user.PasswordHash), $"Le hash BCrypt ne correspond pas pour {definition.Email}.");
            Assert(!string.Equals(password, user.PasswordHash, StringComparison.Ordinal), "Le mot de passe brut a été stocké.");
            Assert(user.OrganizationId is null && user.LinkedPlayerId is null,
                $"Le seed a inventé un rattachement pour {definition.Email}.");
            Assert(users.GetUserClubIdsAsync(user.Id).GetAwaiter().GetResult().Count == 0,
                $"Le seed a attribué un club implicitement à {definition.Email}.");

            AuthResult login = auth.LoginAsync(definition.Email, password).GetAwaiter().GetResult();
            Assert(login.Success && login.User?.Role == definition.Role && login.Session is not null,
                $"La connexion du compte M3 {definition.Email} a échoué.");
        }

        User analyst = users.FindByEmailAsync("analyst@career-manager.test").GetAwaiter().GetResult()!;
        User admin = users.FindByEmailAsync("admin@career-manager.test").GetAwaiter().GetResult()!;
        Assert(analyst.LegacyRole is null && admin.LegacyRole is null,
            "Analyst/Admin ne doivent pas recevoir un rôle legacy approché.");
    }

    private static void IsIdempotent()
    {
        using var environment = new SeedTestDatabase();
        var runner = new DemoAccountSeedRunner();
        string password = NewTestPassword();
        DemoAccountSeedReport first = runner.RunAsync(password, environment.Database).GetAwaiter().GetResult();
        DemoAccountSeedReport second = runner.RunAsync(password, environment.Database).GetAwaiter().GetResult();
        var users = new UserRepository(environment.Factory);
        int demoCount = users.GetAllAsync().GetAwaiter().GetResult()
            .Count(user => DemoAccountSeedRunner.Accounts.Any(account =>
                account.Email.Equals(user.Email, StringComparison.OrdinalIgnoreCase)));
        Assert(first.Created == 9 && second.Created == 0 && second.AlreadyPresent == 9,
            "Le second passage n'a pas reconnu les neuf comptes identiques.");
        Assert(demoCount == 9, "La réexécution a créé des doublons.");
    }

    private static void RejectsMissingOrWeakPasswordBeforeDatabaseCreation()
    {
        string? previous = Environment.GetEnvironmentVariable("CAREER_MANAGER_DEMO_PASSWORD");
        try
        {
            foreach (string? password in new string?[] { null, string.Empty, "weak" })
            {
                string path = Path.Combine(Path.GetTempPath(), $"cm_seed_reject_{Guid.NewGuid():N}.db");
                try
                {
                    var database = new DatabaseInitializer(path);
                    bool rejected = false;
                    try
                    {
                        Environment.SetEnvironmentVariable("CAREER_MANAGER_DEMO_PASSWORD", password);
                        new DemoAccountSeedRunner().RunFromEnvironmentAsync(database).GetAwaiter().GetResult();
                    }
                    catch (InvalidOperationException)
                    {
                        rejected = true;
                    }
                    Assert(rejected, "Un mot de passe absent/faible n'a pas été refusé.");
                    Assert(!File.Exists(path), "La base a été créée avant la validation du mot de passe.");
                }
                finally
                {
                    DeleteDatabaseFiles(path);
                }
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("CAREER_MANAGER_DEMO_PASSWORD", previous);
        }
    }

    private static void PreservesConflictingAccount()
    {
        using var environment = new SeedTestDatabase();
        environment.Database.Initialize();
        var users = new UserRepository(environment.Factory);
        var hasher = new BcryptPasswordHasher();
        string originalPassword = NewTestPassword();
        var existing = new User
        {
            FullName = "Compte réel conservé",
            Email = "admin@career-manager.test",
            PasswordHash = hasher.Hash(originalPassword),
            Role = UserRole.Player,
            CanonicalRole = UserRole.Player,
            Status = AccountStatus.Active
        };
        users.AddAsync(existing).GetAwaiter().GetResult();

        bool refused = false;
        try
        {
            new DemoAccountSeedRunner().RunAsync(NewTestPassword(), environment.Database).GetAwaiter().GetResult();
        }
        catch (InvalidOperationException)
        {
            refused = true;
        }
        User unchanged = users.FindByEmailAsync(existing.Email).GetAwaiter().GetResult()!;
        Assert(refused, "Le seed n'a pas refusé l'adresse réservée déjà utilisée.");
        Assert(unchanged.Id == existing.Id && unchanged.FullName == existing.FullName
            && unchanged.Role == UserRole.Player && unchanged.Status == AccountStatus.Active
            && hasher.Verify(originalPassword, unchanged.PasswordHash),
            "Le seed a modifié le compte préexistant.");
        Assert(users.GetAllAsync().GetAwaiter().GetResult().Count == 1,
            "Le seed a partiellement créé d'autres comptes malgré un conflit connu.");
    }

    private static void OrganizationIsNotAClubMembership()
    {
        using var environment = new SeedTestDatabase();
        new DemoAccountSeedRunner().RunAsync(NewTestPassword(), environment.Database).GetAwaiter().GetResult();
        var users = new UserRepository(environment.Factory);
        User scout = users.FindByEmailAsync("scout@career-manager.test").GetAwaiter().GetResult()!;
        Guid organizationId = Guid.NewGuid();
        Guid explicitClubId = Guid.NewGuid();

        using (var connection = environment.Factory.CreateOpenConnection())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = "UPDATE Users SET OrganizationId=$org WHERE Id=$user; INSERT INTO Clubs(Id,Name) VALUES($club,'Club test');";
            command.Parameters.AddWithValue("$org", organizationId.ToString("D"));
            command.Parameters.AddWithValue("$user", scout.Id.ToString("D"));
            command.Parameters.AddWithValue("$club", explicitClubId.ToString("D"));
            command.ExecuteNonQuery();
        }

        IReadOnlyList<Guid> beforeAssignment = users.GetUserClubIdsAsync(scout.Id).GetAwaiter().GetResult();
        Assert(beforeAssignment.Count == 0, "OrganizationId a été traité comme un ClubId.");
        users.AssignClubAsync(scout.Id, explicitClubId, primary: true).GetAwaiter().GetResult();
        IReadOnlyList<Guid> afterAssignment = users.GetUserClubIdsAsync(scout.Id).GetAwaiter().GetResult();
        Assert(afterAssignment.Count == 1 && afterAssignment[0] == explicitClubId
            && !afterAssignment.Contains(organizationId),
            "La liste de clubs ne correspond pas aux associations explicites UserClubs.");
    }

    private static void PlayersPageUsesServiceScope()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        string? pagePath = null;
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "Carreer_manager", "Pages", "PlayersPage.xaml.cs");
            if (File.Exists(candidate))
            {
                pagePath = candidate;
                break;
            }
            directory = directory.Parent;
        }

        Assert(pagePath is not null, "La source PlayersPage n'a pas été trouvée pour le test fail-closed.");
        string source = File.ReadAllText(pagePath!);
        Assert(source.Contains("if (!App.PlayerAccess.HasReadableScope)", StringComparison.Ordinal),
            "Players n’échoue plus fermé quand la session ou le périmètre est absent.");
        Assert(source.Contains("App.PlayerAccess.SearchAccessiblePlayers(", StringComparison.Ordinal)
            && source.Contains("App.PlayerAccess.GetAccessiblePlayer(playerId)", StringComparison.Ordinal),
            "La liste ou le détail contourne le service qui borne les joueurs accessibles.");
        Assert(source.Contains("Aucune donnée chargée", StringComparison.Ordinal),
            "La page ne signale plus qu'aucune donnée n'est chargée quand l'accès est refusé.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private static string NewTestPassword() => $"T{Guid.NewGuid():N}a1";

    private sealed class SeedTestDatabase : IDisposable
    {
        private readonly string _path = Path.Combine(Path.GetTempPath(), $"cm_seed_test_{Guid.NewGuid():N}.db");
        public DatabaseInitializer Database { get; }
        public DatabaseConnectionFactory Factory { get; }

        public SeedTestDatabase()
        {
            Database = new DatabaseInitializer(_path);
            Factory = new DatabaseConnectionFactory(Database.ConnectionString);
        }

        public void Dispose() => DeleteDatabaseFiles(_path);
    }

    private static void DeleteDatabaseFiles(string path)
    {
        SqliteConnection.ClearAllPools();
        foreach (string file in new[] { path, path + "-wal", path + "-shm" })
        {
            try
            {
                if (File.Exists(file))
                    File.Delete(file);
            }
            catch (IOException)
            {
                // Ne jamais masquer un résultat de test; le nettoyage est best effort.
            }
            catch (UnauthorizedAccessException)
            {
                // Même principe : le test ne dépend pas d'une suppression hors processus.
            }
        }
    }
}
