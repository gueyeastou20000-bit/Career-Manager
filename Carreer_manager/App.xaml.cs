using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Services.Settings;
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

        public static ISettingsRepository Settings { get; } =
            new SqliteSettingsRepository(Database.ConnectionFactory);

        // Utilisateur local provisoire (à remplacer par l'authentification réelle).
        public static LocalUserService CurrentUser { get; } =
            new LocalUserService(Database.ConnectionFactory);

        public static ThemeService Theme { get; } = new();

        // Racine visuelle de la fenêtre principale (pour appliquer le thème en direct).
        public static FrameworkElement? RootElement { get; private set; }

        protected override void OnLaunched(
            Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            Database.Initialize();
            CurrentUser.EnsureExists();

            _window = new MainWindow();

            var settings = Settings.Get(CurrentUser.CurrentUserId);

            if (_window.Content is FrameworkElement root)
            {
                RootElement = root;
                Theme.Apply(settings, root);
            }

            _window.Activate();
        }
    }
}