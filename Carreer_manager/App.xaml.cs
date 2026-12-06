using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;

namespace Carreer_manager
{
    public partial class App : Application
    {
        private Window? _window;

        public App()
        {
            InitializeComponent();
        }

        // Initialisation centrale de la base de données.
        public static DatabaseInitializer Database { get; } = new();

        // Repositories partagés entre les différents modules.
        public static IPlayerRepository Players { get; } =
            new SqlitePlayerRepository(Database.ConnectionFactory);

        public static IScoutingReportRepository ScoutingReports { get; } =
            new SqliteScoutingReportRepository(Database.ConnectionFactory);

        public static IDataAuditTicketRepository AuditTickets { get; } =
            new SqliteDataAuditTicketRepository(Database.ConnectionFactory);

        // --- Module Match & Performance Analysis (membre 4) ---
        public static IMatchRepository Matches { get; } =
            new SqliteMatchRepository(Database.ConnectionFactory);

        public static IMatchEventRepository MatchEvents { get; } =
            new SqliteMatchEventRepository(Database.ConnectionFactory);

        public static IMatchPerformanceRepository MatchPerformances { get; } =
            new SqliteMatchPerformanceRepository(Database.ConnectionFactory);

        public static IPitchEventRepository PitchEvents { get; } =
            new SqlitePitchEventRepository(Database.ConnectionFactory);

        public static IPlayerMatchRatingRepository PlayerMatchRatings { get; } =
            new SqlitePlayerMatchRatingRepository(Database.ConnectionFactory);

        public static IPlayerSeasonStatRepository PlayerSeasonStats { get; } =
            new SqlitePlayerSeasonStatRepository(Database.ConnectionFactory);

        public static IMatchReferenceDataReader MatchReferenceData { get; } =
            new SqliteMatchReferenceDataReader(Database.ConnectionFactory);

        // Services publics du module (utilisables par les autres modules).
        public static IMatchService MatchService { get; } =
            new MatchService(Matches, MatchReferenceData, PlayerMatchRatings);

        public static IMatchEventService MatchEventService { get; } =
            new MatchEventService(Matches, MatchEvents, MatchPerformances, Players, MatchService);

        public static IMatchStatisticsService MatchStatisticsService { get; } =
            new MatchStatisticsService(Matches, MatchPerformances, Players, MatchReferenceData);

        // Point d'intégration avec l'authentification (membre 3) : remplacer cette
        // implémentation par un adaptateur fournissant l'utilisateur authentifié.
        public static IMatchEvaluatorProvider MatchEvaluators { get; } =
            new UnavailableMatchEvaluatorProvider();

        public static IPlayerRatingService PlayerRatingService { get; } =
            new PlayerRatingService(Matches, MatchPerformances, PlayerMatchRatings, Players, MatchEvaluators);

        public static IMatchAnalysisService MatchAnalysisService { get; } =
            new MatchAnalysisService(MatchService, MatchPerformances, PitchEvents, MatchEventService, MatchStatisticsService, Players);

        public static IPerformanceHistoryService PerformanceHistoryService { get; } =
            new PerformanceHistoryService(MatchService, MatchPerformances, PlayerRatingService, Players, PlayerSeasonStats);

        public static IMatchImportService MatchImportService { get; } =
            new MatchImportService(MatchService, MatchPerformances, MatchEvents, Players,
                new SqliteMatchImportWriter(Database.ConnectionFactory));

        protected override void OnLaunched(
            Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            Database.Initialize();

            _window = new MainWindow();
            _window.Activate();
        }
    }
}
