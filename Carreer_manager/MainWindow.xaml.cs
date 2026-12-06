using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Services.Navigation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager;

public sealed partial class MainWindow : Window
{
    private readonly IAuthService _auth;
    private readonly ISessionService _session;
    private readonly IClubService _clubs;
    private readonly INavigationService _navigation;
    private IReadOnlyList<ClubDto> _availableClubs = Array.Empty<ClubDto>();
    private bool _navigationInitialized;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.SetIcon("Assets/AppIcon.ico");

        _auth = App.Services.GetRequiredService<IAuthService>();
        _session = App.Services.GetRequiredService<ISessionService>();
        _clubs = App.Services.GetRequiredService<IClubService>();
        _navigation = App.Services.GetRequiredService<INavigationService>();

        _session.SessionChanged += OnSessionChanged;

        InitializeRegisterControls();
        _ = LoadClubsForRegisterAsync();
        UpdateAuthShellVisibility();
    }

    private void InitializeRegisterControls()
    {
        RegisterRoleBox.ItemsSource = new[]
        {
            UserRole.Player,
            UserRole.Scout,
            UserRole.Manager,
            UserRole.Analyst,
            UserRole.VideoAnalyst
        };
        RegisterRoleBox.SelectedIndex = 0;
    }

    private async Task LoadClubsForRegisterAsync()
    {
        try
        {
            _availableClubs = await _clubs.GetAllAsync();
            var items = new List<string> { "(Aucun club rattaché)" };
            items.AddRange(_availableClubs.Select(c => $"{c.Name} ({c.City})"));
            RegisterClubBox.ItemsSource = items;
            RegisterClubBox.SelectedIndex = 0;
        }
        catch
        {
            // Ignore si non prêt
        }
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        DispatcherQueue.TryEnqueue(UpdateAuthShellVisibility);
    }

    private void UpdateAuthShellVisibility()
    {
        bool authenticated = _session.IsAuthenticated && _session.CurrentUser is not null;

        AuthOverlayGrid.Visibility = authenticated ? Visibility.Collapsed : Visibility.Visible;
        NavView.Visibility = authenticated ? Visibility.Visible : Visibility.Collapsed;
        AppTitleBar.IsPaneToggleButtonVisible = authenticated;
        AppTitleBar.IsBackButtonVisible = authenticated && NavFrame.CanGoBack;

        if (!authenticated)
        {
            return;
        }

        var user = _session.CurrentUser!;
        var session = _session.CurrentSession;

        SessionUserNameText.Text = user.FullName;
        SessionUserEmailText.Text = user.Email;
        SessionRoleBadgeText.Text = $"Rôle : {user.Role} ({user.Status})";
        SessionExpiryBadgeText.Text = session is not null
            ? $"Expire à {session.ExpiresAt.ToLocalTime():HH:mm}"
            : "Session active";

        if (!_navigationInitialized)
        {
            _navigation.CurrentRole = user.Role;
            _navigation.Initialize(NavFrame, NavView);
            _navigationInitialized = true;
        }
        else
        {
            _navigation.RefreshMenuForRole(user.Role);
            _navigation.NavigateTo("Home");
        }

        SelectMenuItemByRoute("Home");
    }

    private void SelectMenuItemByRoute(string routeKey)
    {
        foreach (var obj in NavView.MenuItems)
        {
            if (obj is NavigationViewItem item &&
                string.Equals(item.Tag as string, routeKey, StringComparison.OrdinalIgnoreCase))
            {
                NavView.SelectedItem = item;
                break;
            }
        }
    }

    public void SwitchToAuthTab(bool showRegister)
    {
        LoginPanel.Visibility = showRegister ? Visibility.Collapsed : Visibility.Visible;
        RegisterPanel.Visibility = showRegister ? Visibility.Visible : Visibility.Collapsed;

        ShowLoginTabBtn.Style = (Style)Application.Current.Resources[showRegister ? "CM.SecondaryButton" : "CM.PrimaryButton"];
        ShowRegisterTabBtn.Style = (Style)Application.Current.Resources[showRegister ? "CM.PrimaryButton" : "CM.SecondaryButton"];
    }

    private void ShowLoginTab_Click(object sender, RoutedEventArgs e) => SwitchToAuthTab(false);

    private void ShowRegisterTab_Click(object sender, RoutedEventArgs e) => SwitchToAuthTab(true);

    private void DemoFill_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag)
        {
            var parts = tag.Split('|');
            if (parts.Length == 2)
            {
                SwitchToAuthTab(false);
                LoginEmailBox.Text = parts[0];
                LoginPasswordBox.Password = parts[1];
                LoginInfoBar.IsOpen = false;
            }
        }
    }

    private async void OnLoginSubmitClick(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        LoginInfoBar.IsOpen = false;

        try
        {
            var email = LoginEmailBox.Text ?? string.Empty;
            var pwd = LoginPasswordBox.Password ?? string.Empty;
            var result = await _auth.LoginAsync(email, pwd);

            if (!result.Success)
            {
                LoginInfoBar.Severity = InfoBarSeverity.Error;
                LoginInfoBar.Title = $"Erreur ({result.ErrorCode})";
                LoginInfoBar.Message = result.Message ?? "Échec de connexion.";
                LoginInfoBar.IsOpen = true;
            }
            else
            {
                LoginPasswordBox.Password = string.Empty;
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnRegisterSubmitClick(object sender, RoutedEventArgs e)
    {
        SetBusy(true);
        RegisterInfoBar.IsOpen = false;

        try
        {
            var role = RegisterRoleBox.SelectedItem is UserRole r ? r : UserRole.Player;
            Guid? orgId = null;
            int clubIdx = RegisterClubBox.SelectedIndex;
            if (clubIdx > 0 && clubIdx - 1 < _availableClubs.Count)
            {
                orgId = _availableClubs[clubIdx - 1].Id;
            }

            var req = new RegisterRequest(
                Email: RegisterEmailBox.Text ?? string.Empty,
                Password: RegisterPasswordBox.Password ?? string.Empty,
                ConfirmPassword: RegisterConfirmBox.Password ?? string.Empty,
                FullName: RegisterNameBox.Text ?? string.Empty,
                RequestedRole: role,
                OrganizationId: orgId);

            var result = await _auth.RegisterAsync(req);
            if (result.Success)
            {
                RegisterInfoBar.Severity = InfoBarSeverity.Success;
                RegisterInfoBar.Title = "Compte créé (en attente de validation)";
                RegisterInfoBar.Message = $"Compte {result.User!.Email} créé avec le rôle {result.User.Role}. Statut : {result.User.Status}.";
                RegisterInfoBar.IsOpen = true;

                RegisterPasswordBox.Password = string.Empty;
                RegisterConfirmBox.Password = string.Empty;
            }
            else
            {
                RegisterInfoBar.Severity = InfoBarSeverity.Error;
                RegisterInfoBar.Title = $"Erreur ({result.ErrorCode})";
                RegisterInfoBar.Message = result.Message ?? "Impossible de créer le compte.";
                RegisterInfoBar.IsOpen = true;
            }
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void OnLogoutClick(object sender, RoutedEventArgs e)
    {
        await _auth.LogoutAsync();
        LoginInfoBar.IsOpen = false;
    }

    private void SetBusy(bool busy)
    {
        AuthProgress.IsActive = busy;
        AuthProgress.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        LoginSubmitBtn.IsEnabled = !busy;
        RegisterSubmitBtn.IsEnabled = !busy;
    }

    private void TitleBar_PaneToggleRequested(TitleBar sender, object args)
        => NavView.IsPaneOpen = !NavView.IsPaneOpen;

    private void TitleBar_BackRequested(TitleBar sender, object args)
    {
        _navigation.GoBack();
        AppTitleBar.IsBackButtonVisible = NavFrame.CanGoBack;
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            _navigation.NavigateTo("Settings");
        }
        else if (args.SelectedItem is NavigationViewItem item && item.Tag is string routeKey)
        {
            _navigation.NavigateTo(routeKey);
        }

        AppTitleBar.IsBackButtonVisible = NavFrame.CanGoBack;
    }

    internal object? CurrentFrameContent => NavFrame.Content;

    internal void PrepareLoginForCapture(string email, string password)
    {
        SwitchToAuthTab(false);
        LoginEmailBox.Text = email;
        LoginPasswordBox.Password = password;
    }

    internal async Task TriggerLoginForCaptureAsync()
    {
        var result = await _auth.LoginAsync(LoginEmailBox.Text ?? "", LoginPasswordBox.Password ?? "");
        if (!result.Success)
        {
            LoginInfoBar.Severity = InfoBarSeverity.Error;
            LoginInfoBar.Title = $"Erreur ({result.ErrorCode})";
            LoginInfoBar.Message = result.Message ?? string.Empty;
            LoginInfoBar.IsOpen = true;
        }
    }

    internal void PrepareRegisterForCapture(string name, string email, string pwd, string confirm)
    {
        SwitchToAuthTab(true);
        RegisterNameBox.Text = name;
        RegisterEmailBox.Text = email;
        RegisterPasswordBox.Password = pwd;
        RegisterConfirmBox.Password = confirm;
    }

    internal async Task TriggerRegisterForCaptureAsync()
    {
        var req = new RegisterRequest(
            Email: RegisterEmailBox.Text ?? "",
            Password: RegisterPasswordBox.Password ?? "",
            ConfirmPassword: RegisterConfirmBox.Password ?? "",
            FullName: RegisterNameBox.Text ?? "",
            RequestedRole: UserRole.Player);
        var result = await _auth.RegisterAsync(req);
        if (!result.Success)
        {
            RegisterInfoBar.Severity = InfoBarSeverity.Error;
            RegisterInfoBar.Title = $"Erreur ({result.ErrorCode})";
            RegisterInfoBar.Message = result.Message ?? string.Empty;
            RegisterInfoBar.IsOpen = true;
        }
    }
}
