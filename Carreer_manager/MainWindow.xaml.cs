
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

        SelectHomeMenuItem();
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
