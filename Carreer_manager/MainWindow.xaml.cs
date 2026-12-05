using Carreer_manager.Domain.Enums;
using Carreer_manager.Services.Navigation;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager
{
    public sealed partial class MainWindow : Window
    {
        private readonly INavigationService _navigationService = new NavigationService();
        private bool _isInitializingRoles;

        public MainWindow()
        {
            InitializeComponent();

            ExtendsContentIntoTitleBar = true;
            SetTitleBar(AppTitleBar);
            AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
            AppWindow.SetIcon("Assets/AppIcon.ico");

            _isInitializingRoles = true;
            RoleComboBox.ItemsSource = Enum.GetValues<UserRole>();
            RoleComboBox.SelectedItem = _navigationService.CurrentRole;
            _isInitializingRoles = false;

            _navigationService.Initialize(NavFrame, NavView);
            SelectFirstMenuItem();
        }

        private void TitleBar_PaneToggleRequested(TitleBar sender, object args)
        {
            NavView.IsPaneOpen = !NavView.IsPaneOpen;
        }

        private void TitleBar_BackRequested(TitleBar sender, object args)
        {
            _navigationService.GoBack();
        }

        private void RoleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isInitializingRoles || RoleComboBox.SelectedItem is not UserRole selectedRole)
            {
                return;
            }

            _navigationService.RefreshMenuForRole(selectedRole);
            _navigationService.NavigateTo("Home");
            SelectFirstMenuItem();
        }

        private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
        {
            if (args.IsSettingsSelected)
            {
                _navigationService.NavigateTo("Settings");
            }
            else if (args.SelectedItem is NavigationViewItem item && item.Tag is string routeKey)
            {
                _navigationService.NavigateTo(routeKey);
            }
        }

        private void SelectFirstMenuItem()
        {
            if (NavView.MenuItems.Count > 0)
            {
                NavView.SelectedItem = NavView.MenuItems[0];
            }
        }
    }
}
