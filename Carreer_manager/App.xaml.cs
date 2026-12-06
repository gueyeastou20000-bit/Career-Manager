using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Contracts;
using Carreer_manager.Data;
using Carreer_manager.Services;
using Carreer_manager.Services.DI;
using Carreer_manager.Services.Navigation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace Carreer_manager;

public partial class App : Application
{
    private Window? _window;

    /// <summary>
    /// Conteneur d'injection de dépendances, accessible partout via App.Services.
    /// </summary>
    public static IServiceProvider Services { get; private set; } = null!;

    public App()
    {
        InitializeComponent();
        Services = ConfigureServices();
    }

    private static IServiceProvider ConfigureServices()
    {
        var services = new AppServiceCollection();

        // ── Données & Initialisation ─────────────────────────────
        services.AddSingleton<DbConnectionFactory>();
        services.AddSingleton<UserRepository>();
        services.AddSingleton<SessionRepository>();
        services.AddSingleton<LeagueRepository>();
        services.AddSingleton<ClubRepository>();
        services.AddSingleton<CompetitionRepository>();
        services.AddSingleton<DatabaseInitializer>();

        // ── Sécurité, Authentification, Sessions & Accès IA ──────
        services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
        services.AddSingleton<ISessionService, SessionService>();
        services.AddSingleton<IAuthService, AuthService>();
        services.AddSingleton<IIdentityAccessService, IdentityAccessService>();

        // ── Services Métier Membre 3 (Comptes, Clubs, Ligues) ────
        services.AddSingleton<IAccountService, AccountService>();
        services.AddSingleton<IClubService, ClubService>();
        services.AddSingleton<ILeagueCompetitionService, LeagueCompetitionService>();

        // ── Navigation ───────────────────────────────────────────
        services.AddSingleton<INavigationService, NavigationService>();

        return services.BuildServiceProvider();
    }

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        var dbInit = Services.GetRequiredService<DatabaseInitializer>();
        await dbInit.InitializeAsync();

        // 2. Création de la fenêtre principale
        var mainWindow = new MainWindow();
        _window = mainWindow;
        _window.Activate();

        var captureDir = Environment.GetEnvironmentVariable("CM_CAPTURE_DIR");
        if (!string.IsNullOrWhiteSpace(captureDir))
        {
            await ScreenshotTourHelper.RunIfRequestedAsync(mainWindow, captureDir);
        }
    }
}
