using CanonicalUserRole = Carreer_manager.Domain.Enums.UserRole;
using LegacyUserRole = Carreer_manager.Enums.UserRole;
using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Services.Navigation;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager;

public sealed partial class MainWindow : Window
{
    private readonly INavigationService _navigationService = new NavigationService();
    private readonly IAuthService _authService;
    private readonly ISessionService _sessionService;
    private bool _loginInProgress;
    private bool _navigationAvailable;

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.TitleBar.PreferredHeightOption = TitleBarHeightOption.Tall;
        AppWindow.SetIcon("Assets/AppIcon.ico");

        _authService = App.AuthService;
        _sessionService = App.SessionService;
        _sessionService.SessionChanged += SessionChanged;

        _navigationService.Initialize(NavFrame, NavView);
        _navigationService.ClearMenu();
        UpdateAuthenticationShell();
        _ = RestoreCurrentProcessSessionAsync();
    }

    private async Task RestoreCurrentProcessSessionAsync()
    {
        try
        {
            await _sessionService.ValidateCurrentSessionAsync();
        }
        catch
        {
            await _sessionService.EndSessionAsync();
        }

        UpdateAuthenticationShell();
    }

    private void SessionChanged(object? sender, EventArgs e)
        => DispatcherQueue.TryEnqueue(UpdateAuthenticationShell);

    private void UpdateAuthenticationShell()
    {
        bool authenticated = _sessionService.IsAuthenticated && _sessionService.CurrentUser is not null;
        AuthOverlay.Visibility = authenticated ? Visibility.Collapsed : Visibility.Visible;
        if (!authenticated)
        {
            _navigationAvailable = false;
            NavView.Visibility = Visibility.Collapsed;
            AppTitleBar.IsPaneToggleButtonVisible = false;
            _navigationService.ClearMenu();
            AuthenticatedUserNameText.Text = string.Empty;
            AuthenticatedUserRoleText.Text = string.Empty;
            LoginPasswordBox.Password = string.Empty;
            return;
        }

        UserDto user = _sessionService.CurrentUser!;
        AuthenticatedUserNameText.Text = user.FullName;
        AuthenticatedUserRoleText.Text = $"Rôle M3 : {user.Role}";

        if (TryMapNavigationRole(user.Role, out LegacyUserRole navigationRole))
        {
            _navigationAvailable = true;
            NavView.Visibility = Visibility.Visible;
            _navigationService.RefreshMenuForRole(navigationRole);
            _navigationService.NavigateTo("Home");
            SelectHomeMenuItem();
            AppTitleBar.IsPaneToggleButtonVisible = NavView.MenuItems.Count > 0;
        }
        else
        {
            // Analyst et Admin n'ont pas encore d'équivalent legacy pour la
            // navigation. Aucun rôle de substitution ne leur est accordé.
            _navigationAvailable = false;
            NavView.Visibility = Visibility.Collapsed;
            _navigationService.ClearMenu();
            AppTitleBar.IsPaneToggleButtonVisible = false;
        }
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        if (_loginInProgress)
            return;

        string email = LoginEmailTextBox.Text?.Trim() ?? string.Empty;
        string password = LoginPasswordBox.Password ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ShowLoginError("Saisissez votre email et votre mot de passe.");
            return;
        }

        _loginInProgress = true;
        LoginButton.IsEnabled = false;
        LoginProgressRing.Visibility = Visibility.Visible;
        LoginProgressRing.IsActive = true;
        LoginInfoBar.IsOpen = false;

        try
        {
            AuthResult result = await _authService.LoginAsync(email, password);
            if (!result.Success)
            {
                ShowLoginError("Identifiants invalides ou compte non disponible.");
                return;
            }

            LoginPasswordBox.Password = string.Empty;
            UpdateAuthenticationShell();
        }
        catch
        {
            ShowLoginError("Connexion indisponible. Réessayez plus tard.");
        }
        finally
        {
            _loginInProgress = false;
            LoginButton.IsEnabled = true;
            LoginProgressRing.IsActive = false;
            LoginProgressRing.Visibility = Visibility.Collapsed;
        }
    }

    private async void LogoutButton_Click(object sender, RoutedEventArgs e)
    {
        try { await _authService.LogoutAsync(); }
        catch { await _sessionService.EndSessionAsync(); }
        UpdateAuthenticationShell();
    }

    private void ShowLoginError(string message)
    {
        LoginInfoBar.Message = message;
        LoginInfoBar.IsOpen = true;
    }

    private void TitleBar_PaneToggleRequested(TitleBar sender, object args)
        => NavView.IsPaneOpen = !NavView.IsPaneOpen;

    private void TitleBar_BackRequested(TitleBar sender, object args)
        => _navigationService.GoBack();

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (!_sessionService.IsAuthenticated || !_navigationAvailable)
            return;
        if (args.IsSettingsSelected)
        {
            _navigationService.NavigateTo("Settings");
            return;
        }
        if (args.SelectedItem is NavigationViewItem item && item.Tag is string routeKey)
            _navigationService.NavigateTo(routeKey);
    }

    private void SelectHomeMenuItem()
    {
        foreach (object menuItem in NavView.MenuItems)
        {
            if (menuItem is NavigationViewItem item && item.Tag is "Home")
            {
                NavView.SelectedItem = item;
                return;
            }
        }
    }

    private static bool TryMapNavigationRole(CanonicalUserRole role, out LegacyUserRole legacy)
    {
        legacy = role switch
        {
            CanonicalUserRole.Scout => LegacyUserRole.Scout,
            CanonicalUserRole.VideoAnalyst => LegacyUserRole.VideoAnalyst,
            CanonicalUserRole.Manager => LegacyUserRole.Manager,
            CanonicalUserRole.Player => LegacyUserRole.Player,
            CanonicalUserRole.DataModerator => LegacyUserRole.DataModerator,
            CanonicalUserRole.SystemAdmin => LegacyUserRole.SystemAdmin,
            _ => default
        };
        return role is not (CanonicalUserRole.Analyst or CanonicalUserRole.Admin)
            && Enum.IsDefined(legacy);
    }
}
