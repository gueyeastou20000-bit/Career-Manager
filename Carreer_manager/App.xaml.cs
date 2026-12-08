using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Contracts;
using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Services.Matches;
using Carreer_manager.Services.Players;
using Carreer_manager.Services.ReferenceData;
using Carreer_manager.Services.Settings;
using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Configuration;
using Carreer_manager.Services.AI.Context;
using Carreer_manager.Services.AI.Manager;
using Carreer_manager.Services.AI.Orchestration;
using Carreer_manager.Services.AI.Providers;
using Microsoft.UI.Xaml;

namespace Carreer_manager
{
    public partial class App : Application
    {
        private Window? _window;
        public static Window? MainAppWindow { get; private set; }

        public App()
        {
            InitializeComponent();
            UnhandledException += (_, e) => LogUnhandled("UI", e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (_, e) => LogUnhandled("AppDomain", e.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (_, e) => LogUnhandled("Task", e.Exception);
        }

        // Journal local des exceptions non gérées, pour diagnostiquer un crash
        // sans débogueur : %LOCALAPPDATA%\Carreer_manager\logs\unhandled.log
        private static void LogUnhandled(string source, Exception? exception)
        {
            try
            {
                string folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Carreer_manager", "logs");
                Directory.CreateDirectory(folder);
                File.AppendAllText(Path.Combine(folder, "unhandled.log"),
                    $"[{DateTimeOffset.Now:O}] {source}: {exception}{Environment.NewLine}{Environment.NewLine}");
            }
            catch
            {
                // Le journal ne doit jamais provoquer lui-même un crash.
            }
        }

        public static DatabaseInitializer Database { get; } = new();

        // M3 Auth/Session socle. Aucun raccordement aux autorisations IA ou à l'UI
        // n'est effectué dans cette mission.
        public static UserRepository Users { get; } = new(Database.ConnectionFactory);
        public static SessionRepository Sessions { get; } = new(Database.ConnectionFactory);
        public static IPasswordHasher PasswordHasher { get; } = new BcryptPasswordHasher();
        public static ISessionService SessionService { get; } = new SessionService(Sessions, Users);
        public static IAuthService AuthService { get; } = new AuthService(Users, PasswordHasher, SessionService);

        private static ICurrentIdentityProvider ManagerAiIdentity { get; } = new ManagerCurrentIdentityProvider(SessionService, Users);
        private static IAiContextResourceAuthorizer ManagerAiResourceAuthorizer { get; } = new ManagerClubContextAuthorizer(Users);
        private static IAiContextDataProvider ManagerAiDataProvider { get; } = new ManagerAiContextDataProvider(
            Users, new SqliteClubRepository(Database.ConnectionFactory), new SqlitePlayerRepository(Database.ConnectionFactory),
            new SqliteMatchPerformanceRepository(Database.ConnectionFactory));
        private static AiContextPolicy ManagerAiContextPolicy { get; } = new(
            maxItems: 32,
            maxFieldCharacters: 512,
            maxContextCharacters: 6000,
            allowedFields: new[] { "ClubName", "IsPrimaryClub", "RosterCount", "PositionCounts", "PerformanceRecords", "MinutesPlayed", "Goals", "Assists", "PassesCompleted", "PassesAttempted", "Interceptions", "Tackles" },
            allowedSensitivities: new[] { AiContextSensitivity.Internal });
        private static IAiContextEngine ManagerAiContextEngine { get; } = new AiContextEngine(
            ManagerAiIdentity, new AiAuthorizationService(ManagerAiIdentity), ManagerAiResourceAuthorizer,
            ManagerAiDataProvider, ManagerAiContextPolicy);
        private static IAiProvider AiProvider { get; } = new OpenRouterAiProvider(new HttpClient(), OpenRouterOptions.FromEnvironment());
        private static IAiOrchestrator AiOrchestrator { get; } = new AiOrchestrator(ManagerAiContextEngine, AiProvider);
        public static ManagerAiAnalysisService ManagerAiAnalysis { get; } = new(SessionService, Users, AiOrchestrator);
        public static Services.Scouting.ScoutingWorkflowService ScoutingWorkflow { get; } = new(Database.ConnectionFactory, SessionService, Users);
        public static Services.Scouting.ScoutWritingAssistant ScoutWriting { get; } = new(AiProvider, ScoutingWorkflow);
        /// <summary>Dossier média : CAREER_MANAGER_MEDIA_ROOT, sinon « Media » à côté de la base.</summary>
        public static string MediaRoot { get; } =
            Environment.GetEnvironmentVariable("CAREER_MANAGER_MEDIA_ROOT") is { Length: > 0 } configuredMediaRoot
                ? configuredMediaRoot
                : Database.MediaRoot;
        public static Services.Moderation.PlayerContentService PlayerContent { get; } = new(Database.ConnectionFactory, SessionService, Users, MediaRoot);
        public static Services.Analysis.CompetitionAnalysisService CompetitionAnalysis { get; } = new(Database.ConnectionFactory);

        public static IPlayerRepository Players { get; } = new SqlitePlayerRepository(Database.ConnectionFactory);
        public static ILeagueRepository Leagues { get; } = new SqliteLeagueRepository(Database.ConnectionFactory);
        public static IClubRepository Clubs { get; } = new SqliteClubRepository(Database.ConnectionFactory);
        public static ICompetitionRepository Competitions { get; } = new SqliteCompetitionRepository(Database.ConnectionFactory);
        public static ReferenceDataService ReferenceData { get; } = new(Leagues, Clubs, Competitions);
        public static IPlayerMediaRepository PlayerMedia { get; } = new SqlitePlayerMediaRepository(Database.ConnectionFactory);
        public static PlayerAccessService PlayerAccess { get; } = new(SessionService, Users, Players);
        public static PlayerMediaService PlayerMediaService { get; } = new(
            PlayerMedia,
            PlayerAccess,
            new PlayerMediaPathPolicy(MediaRoot));
        public static IScoutingReportRepository ScoutingReports { get; } = new SqliteScoutingReportRepository(Database.ConnectionFactory);
        public static IDataAuditTicketRepository AuditTickets { get; } = new SqliteDataAuditTicketRepository(Database.ConnectionFactory);
        public static ISettingsRepository Settings { get; } = new SqliteSettingsRepository(Database.ConnectionFactory);
        public static ThemeService Theme { get; } = new();
        public static FrameworkElement? RootElement { get; private set; }
        public static Guid SettingsUserId => SessionService.CurrentUser?.Id ?? Guid.Empty;

        public static IMatchRepository Matches { get; } = new SqliteMatchRepository(Database.ConnectionFactory);
        public static IMatchEventRepository MatchEvents { get; } = new SqliteMatchEventRepository(Database.ConnectionFactory);
        public static IMatchPerformanceRepository MatchPerformances { get; } = new SqliteMatchPerformanceRepository(Database.ConnectionFactory);
        public static IPitchEventRepository PitchEvents { get; } = new SqlitePitchEventRepository(Database.ConnectionFactory);
        public static IPlayerMatchRatingRepository PlayerMatchRatings { get; } = new SqlitePlayerMatchRatingRepository(Database.ConnectionFactory);
        public static IPlayerSeasonStatRepository PlayerSeasonStats { get; } = new SqlitePlayerSeasonStatRepository(Database.ConnectionFactory);
        public static IMatchReferenceDataReader MatchReferenceData { get; } = new SqliteMatchReferenceDataReader(Database.ConnectionFactory);

        public static IMatchService MatchService { get; } = new MatchService(Matches, MatchReferenceData, PlayerMatchRatings);
        public static IMatchEventService MatchEventService { get; } = new MatchEventService(Matches, MatchEvents, MatchPerformances, Players, MatchService);
        public static IMatchStatisticsService MatchStatisticsService { get; } = new MatchStatisticsService(Matches, MatchPerformances, Players, MatchReferenceData);

        // L'évaluateur M4 reste volontairement indisponible jusqu'à la mission dédiée.
        public static IMatchEvaluatorProvider MatchEvaluators { get; } = new UnavailableMatchEvaluatorProvider();
        public static IPlayerRatingService PlayerRatingService { get; } = new PlayerRatingService(Matches, MatchPerformances, PlayerMatchRatings, Players, MatchEvaluators);
        public static IMatchAnalysisService MatchAnalysisService { get; } = new MatchAnalysisService(MatchService, MatchPerformances, PitchEvents, MatchEventService, MatchStatisticsService, Players);
        public static IPerformanceHistoryService PerformanceHistoryService { get; } = new PerformanceHistoryService(MatchService, MatchPerformances, PlayerRatingService, Players, PlayerSeasonStats);
        public static IMatchImportService MatchImportService { get; } = new MatchImportService(MatchService, MatchPerformances, MatchEvents, Players, new SqliteMatchImportWriter(Database.ConnectionFactory));

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            Database.Initialize();
            _window = new MainWindow();
            MainAppWindow = _window;
            if (_window.Content is FrameworkElement root)
            {
                RootElement = root;
            }
            _window.Activate();
        }
    }
}
