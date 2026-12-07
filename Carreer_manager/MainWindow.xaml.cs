using Carreer_manager.Enums;
using Carreer_manager.Services.Navigation;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager;

public sealed partial class MainWindow : Window
{
    private readonly INavigationService _navigationService =
        new NavigationService();

    private bool _isInitializingRoles;
    private bool _isSelectingStart;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.TitleBar.PreferredHeightOption =
            TitleBarHeightOption.Tall;

        AppWindow.SetIcon("Assets/AppIcon.ico");

        InitializeRoleSelector();

        _navigationService.Initialize(NavFrame, NavView);

        SelectStartMenuItem();
    }

    private void InitializeRoleSelector()
    {
        _isInitializingRoles = true;

        RoleComboBox.ItemsSource = Enum.GetValues<UserRole>();
        RoleComboBox.SelectedItem = _navigationService.CurrentRole;

        _isInitializingRoles = false;
    }

    private void TitleBar_PaneToggleRequested(
        TitleBar sender,
        object args)
    {
        NavView.IsPaneOpen = !NavView.IsPaneOpen;
    }

    private void TitleBar_BackRequested(
        TitleBar sender,
        object args)
    {
        _navigationService.GoBack();
    }

    private void RoleComboBox_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
    {
        if (_isInitializingRoles ||
            RoleComboBox.SelectedItem is not UserRole selectedRole)
        {
            return;
        }

        _navigationService.RefreshMenuForRole(selectedRole);
        _navigationService.NavigateTo("Home");

        SelectHomeMenuItem();
    }

    private void NavView_SelectionChanged(
        NavigationView sender,
        NavigationViewSelectionChangedEventArgs args)
    {
        // La navigation de démarrage est faite explicitement dans SelectStartMenuItem.
        if (_isSelectingStart)
            return;

        if (args.IsSettingsSelected)
        {
            _navigationService.NavigateTo("Settings");
            return;
        }

        if (args.SelectedItem is NavigationViewItem item &&
            item.Tag is string routeKey)
        {
            _navigationService.NavigateTo(routeKey);
        }
    }

    // Ouvre la page de démarrage choisie dans les Paramètres (accueil par défaut).
    private void SelectStartMenuItem()
    {
        string startKey = "Home";

        try
        {
            startKey = App.Settings.Get(App.CurrentUser.CurrentUserId).StartPage;
        }
        catch
        {
            // En cas de problème de lecture, on retombe sur l'accueil.
        }

        foreach (object menuItem in NavView.MenuItems)
        {
            if (menuItem is NavigationViewItem item &&
                item.Tag is string routeKey &&
                string.Equals(routeKey, startKey, StringComparison.OrdinalIgnoreCase))
            {
                _isSelectingStart = true;
                try
                {
                    NavView.SelectedItem = item;
                }
                finally
                {
                    _isSelectingStart = false;
                }

                _navigationService.NavigateTo(routeKey);
                return;
            }
        }

        // Page absente du menu (rôle sans accès, par exemple) : accueil.
        SelectHomeMenuItem();
    }

    private void SelectHomeMenuItem()
    {
        foreach (object menuItem in NavView.MenuItems)
        {
            if (menuItem is NavigationViewItem item &&
                item.Tag is string routeKey &&
                routeKey == "Home")
            {
                NavView.SelectedItem = item;
                return;
            }
        }
    }
}