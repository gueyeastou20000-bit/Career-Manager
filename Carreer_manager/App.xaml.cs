using Carreer_manager.Data;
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

        public static DatabaseInitializer Database { get; } = new();

        protected override void OnLaunched(Microsoft.UI.Xaml.LaunchActivatedEventArgs args)
        {
            Database.Initialize();

            _window = new MainWindow();
            _window.Activate();
        }
    }
}
