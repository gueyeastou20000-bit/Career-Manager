using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Contracts;
using Carreer_manager.Data;
using Carreer_manager.Services;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Tests;

internal sealed class TestEnvironment : IAsyncDisposable
{
    public string TempFolder { get; }
    public DbConnectionFactory Factory { get; }
    public UserRepository UserRepo { get; }
    public SessionRepository SessionRepo { get; }
    public LeagueRepository LeagueRepo { get; }
    public ClubRepository ClubRepo { get; }
    public CompetitionRepository CompetitionRepo { get; }
    public IPasswordHasher Hasher { get; }
    public DatabaseInitializer Initializer { get; }
    public SessionService SessionService { get; }
    public AuthService AuthService { get; }
    public IdentityAccessService IdentityAccessService { get; }
    public AccountService AccountService { get; }
    public ClubService ClubService { get; }
    public LeagueCompetitionService LeagueCompetitionService { get; }

    private TestEnvironment(TimeSpan? sessionLifetime = null)
    {
        TempFolder = Path.Combine(Path.GetTempPath(), "cm_tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(TempFolder);

        Factory = new DbConnectionFactory("test_career.db", TempFolder);
        UserRepo = new UserRepository(Factory);
        SessionRepo = new SessionRepository(Factory);
        LeagueRepo = new LeagueRepository(Factory);
        ClubRepo = new ClubRepository(Factory);
        CompetitionRepo = new CompetitionRepository(Factory);
        Hasher = new BcryptPasswordHasher();

        Initializer = new DatabaseInitializer(Factory, UserRepo, LeagueRepo, ClubRepo, CompetitionRepo, Hasher);
        SessionService = new SessionService(SessionRepo, UserRepo, sessionLifetime);
        AuthService = new AuthService(UserRepo, Hasher, SessionService, ClubRepo);
        IdentityAccessService = new IdentityAccessService(SessionService, SessionRepo, UserRepo, ClubRepo, LeagueRepo, CompetitionRepo);
        AccountService = new AccountService(UserRepo, ClubRepo, SessionRepo);
        ClubService = new ClubService(ClubRepo, LeagueRepo);
        LeagueCompetitionService = new LeagueCompetitionService(LeagueRepo, CompetitionRepo, ClubRepo);
    }

    public static async Task<TestEnvironment> CreateAsync(TimeSpan? sessionLifetime = null)
    {
        var env = new TestEnvironment(sessionLifetime);
        await env.Initializer.InitializeAsync();
        return env;
    }

    public ValueTask DisposeAsync()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            if (Directory.Exists(TempFolder))
            {
                Directory.Delete(TempFolder, recursive: true);
            }
        }
        catch
        {
            // Nettoyage best-effort sous Windows
        }

        return ValueTask.CompletedTask;
    }
}
