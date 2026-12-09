using CanonicalUserRole = Carreer_manager.Domain.Enums.UserRole;
using LegacyUserRole = Carreer_manager.Enums.UserRole;
using Carreer_manager.Auth;
using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Models;
using Carreer_manager.Services.Navigation;
using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System.Text.RegularExpressions;

namespace Carreer_manager;

public sealed partial class MainWindow : Window
{
    private readonly INavigationService _navigationService = new NavigationService();
    private readonly IAuthService _authService;
    private readonly ISessionService _sessionService;
    private bool _loginInProgress;
    private bool _registerInProgress;
    private bool _navigationAvailable;
    private bool _isSelectingStart;

    private static readonly CanonicalUserRole[] PublicRegistrationRoles =
    {
        CanonicalUserRole.Player,
        CanonicalUserRole.Scout,
        CanonicalUserRole.Manager,
        CanonicalUserRole.Analyst,
        CanonicalUserRole.VideoAnalyst
    };

    private static readonly Carreer_manager.Models.PlayerLevel[] RegistrationLevels =
    {
        Carreer_manager.Models.PlayerLevel.Amateur,
        Carreer_manager.Models.PlayerLevel.SemiProfessional
    };

    private static readonly string[] RegistrationPositions =
        { "Gardien", "Défenseur", "Milieu défensif", "Milieu offensif", "Attaquant" };

    private void RegisterRoleComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (RegisterPlayerPanel is null) return;
        RegisterPlayerPanel.Visibility = RegisterRoleComboBox.SelectedItem is CanonicalUserRole.Player
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private bool ValidatePlayerRegistration(out DateOnly birthDate)
    {
        birthDate = default;
        string club = RegisterClubTextBox.Text?.Trim() ?? string.Empty;
        bool valid = club.Length >= 2 && RegisterBirthDatePicker.Date is not null
            && RegisterLevelComboBox.SelectedIndex >= 0 && RegisterPositionComboBox.SelectedIndex >= 0;
        if (RegisterBirthDatePicker.Date is DateTimeOffset date) birthDate = DateOnly.FromDateTime(date.Date);
        SetValidation(RegisterPlayerValidation, valid, "Indiquez votre club, votre poste et votre date de naissance.");
        return valid;
    }

    private static readonly Regex EmailPattern = new(
        @"^[^@\s]+@[^@\s]+\.[^@\s]+$",
        RegexOptions.CultureInvariant);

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
        RegisterLevelComboBox.ItemsSource = RegistrationLevels.Select(l => l.Label()).ToArray();
        RegisterLevelComboBox.SelectedIndex = 0;
        RegisterPositionComboBox.ItemsSource = RegistrationPositions;
        RegisterPositionComboBox.SelectedIndex = 0;
        RegisterBirthDatePicker.MaxDate = DateTimeOffset.Now.AddYears(-10);
        RegisterRoleComboBox.ItemsSource = PublicRegistrationRoles;
        RegisterRoleComboBox.SelectedIndex = 0;

        _navigationService.Initialize(NavFrame, NavView);
        _navigationService.ClearMenu();
        UpdateAuthenticationShell();
        _ = RestoreCurrentProcessSessionAsync();
    }

    private void ShowRegisterButton_Click(object sender, RoutedEventArgs e)
    {
        if (_sessionService.IsAuthenticated)
            return;

        LoginPanel.Visibility = Visibility.Collapsed;
        RegisterPanel.Visibility = Visibility.Visible;
        LoginInfoBar.IsOpen = false;
        RegisterInfoBar.IsOpen = false;
    }

    private void ShowLoginButton_Click(object sender, RoutedEventArgs e)
    {
        RegisterPanel.Visibility = Visibility.Collapsed;
        LoginPanel.Visibility = Visibility.Visible;
        RegisterInfoBar.IsOpen = false;
        LoginInfoBar.IsOpen = false;
    }

    private void AuthOverlay_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        bool compact = e.NewSize.Width < 980;
        AuthBrandPanel.Visibility = compact ? Visibility.Collapsed : Visibility.Visible;
        AuthContentGrid.ColumnDefinitions[0].Width = compact
            ? new GridLength(0)
            : new GridLength(1, GridUnitType.Star);
        AuthContentGrid.ColumnDefinitions[1].Width = compact
            ? new GridLength(1, GridUnitType.Star)
            : new GridLength(420);
        Grid.SetColumn(AuthFormScroller, 1);
        AuthContentGrid.Padding = compact ? new Thickness(16, 12, 16, 12) : new Thickness(48, 32, 48, 32);
        AuthFormScroller.HorizontalAlignment = compact ? HorizontalAlignment.Stretch : HorizontalAlignment.Right;
        AuthFormScroller.VerticalAlignment = VerticalAlignment.Stretch;
        AuthCard.Padding = compact ? new Thickness(20) : new Thickness(30);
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
        NoWorkspacePanel.Visibility = Visibility.Collapsed;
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
        AuthenticatedUserRoleText.Text = user.Role switch
        {
            CanonicalUserRole.Player => "Joueur",
            CanonicalUserRole.Scout => "Scout",
            CanonicalUserRole.Manager => "Manager",
            CanonicalUserRole.Analyst => "Analyste",
            CanonicalUserRole.VideoAnalyst => "Analyste vidéo",
            CanonicalUserRole.DataModerator => "Modérateur de données",
            CanonicalUserRole.Admin => "Administrateur",
            CanonicalUserRole.SystemAdmin => "Administrateur système",
            _ => user.Role.ToString()
        };
        UserAvatar.DisplayName = user.FullName;
        System.Diagnostics.Debug.WriteLine($"[DIAG AuthShell] Utilisateur authentifié : {user.FullName} ({user.Role})");

        if (TryMapNavigationRole(user.Role, out LegacyUserRole navigationRole))
        {
            _navigationAvailable = true;
            NavView.Visibility = Visibility.Visible;
            _navigationService.RefreshMenuForRole(navigationRole);
            if (App.RootElement is { } root)
                App.Theme.Apply(App.Settings.Get(user.Id), root);
            NavigateToSavedStartPage(user);
            AppTitleBar.IsPaneToggleButtonVisible = NavView.MenuItems.Count > 0;
        }
        else
        {
            // Rôle inconnu : aucun espace de navigation n'est accordé.
            _navigationAvailable = false;
            NavView.Visibility = Visibility.Collapsed;
            _navigationService.ClearMenu();
            AppTitleBar.IsPaneToggleButtonVisible = false;
            NoWorkspaceText.Text =
                $"Connecté en tant que {user.FullName} (rôle {user.Role}). " +
                "Aucun espace de travail n'est encore disponible pour ce rôle dans l'application.";
            NoWorkspacePanel.Visibility = Visibility.Visible;
        }
    }

    private async void LoginButton_Click(object sender, RoutedEventArgs e)
    {
        if (_loginInProgress)
            return;

        System.Diagnostics.Debug.WriteLine("[DIAG Login] 1. Clic sur le bouton de connexion détecté.");
        string email = LoginEmailTextBox.Text?.Trim() ?? string.Empty;
        string password = LoginPasswordBox.Password ?? string.Empty;
        System.Diagnostics.Debug.WriteLine($"[DIAG Login] 2. Champs de connexion récupérés (Email: {email}).");
        if (!ValidateLoginFields(email, password))
            return;

        _loginInProgress = true;
        LoginButton.IsEnabled = false;
        LoginProgressRing.Visibility = Visibility.Visible;
        LoginProgressRing.IsActive = true;
        LoginInfoBar.IsOpen = false;

        try
        {
            System.Diagnostics.Debug.WriteLine("[DIAG Login] 3. Authentification en cours (_authService.LoginAsync)...");
            AuthResult result = await _authService.LoginAsync(email, password);
            System.Diagnostics.Debug.WriteLine($"[DIAG Login] 4. Résultat de l'authentification : Success={result.Success}, ErrorCode={result.ErrorCode}");
            if (!result.Success)
            {
                if (result.ErrorCode == AuthService.ErrInvalidEmail)
                    SetValidation(LoginEmailValidation, false, "Saisissez une adresse email valide.");
                else
                    ShowLoginError(GetLoginMessage(result));
                return;
            }

            if (_sessionService.CurrentUser is UserDto userDto)
            {
                System.Diagnostics.Debug.WriteLine($"[DIAG Login] 5. Utilisateur identifié : Id={userDto.Id}, Rôle={userDto.Role}");
            }
            System.Diagnostics.Debug.WriteLine("[DIAG Login] 6. Chargement du contexte utilisateur terminé.");

            LoginPasswordBox.Password = string.Empty;
            UpdateAuthenticationShell();
            System.Diagnostics.Debug.WriteLine("[DIAG Login] 7. Navigation vers l'espace correspondant au rôle demandée.");
        }
        catch (Exception ex)
        {
            string err = $"Exception lors de la connexion :\nType: {ex.GetType().FullName}\nMessage: {ex.Message}\nStack: {ex.StackTrace}";
            System.Diagnostics.Debug.WriteLine($"[DIAG ERROR Login] {err}");
            ShowLoginError("Connexion indisponible : " + ex.Message);
        }
        finally
        {
            _loginInProgress = false;
            LoginButton.IsEnabled = true;
            LoginProgressRing.IsActive = false;
            LoginProgressRing.Visibility = Visibility.Collapsed;
        }
    }

    private async Task ShowDiagDialogAsync(string title, string message)
    {
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = this.Content.XamlRoot,
                RequestedTheme = ElementTheme.Dark,
                Title = title,
                Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                CloseButtonText = "OK"
            };
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DIAG ERROR Dialog] {ex}");
        }
    }

    private async void RegisterButton_Click(object sender, RoutedEventArgs e)
    {
        if (_registerInProgress)
            return;

        string fullName = RegisterFullNameTextBox.Text?.Trim() ?? string.Empty;
        string email = RegisterEmailTextBox.Text?.Trim() ?? string.Empty;
        string password = RegisterPasswordBox.Password ?? string.Empty;
        string confirmation = RegisterConfirmPasswordBox.Password ?? string.Empty;
        if (!ValidateRegistrationFields(fullName, email, password, confirmation,
                RegisterRoleComboBox.SelectedItem, out CanonicalUserRole requestedRole))
            return;

        DateOnly playerBirthDate = default;
        bool isPlayer = requestedRole == CanonicalUserRole.Player;
        if (isPlayer && !ValidatePlayerRegistration(out playerBirthDate))
            return;

        _registerInProgress = true;
        RegisterButton.IsEnabled = false;
        RegisterProgressRing.Visibility = Visibility.Visible;
        RegisterProgressRing.IsActive = true;
        RegisterInfoBar.IsOpen = false;

        try
        {
            RegisterRequest request = new(email, password, confirmation, fullName, requestedRole);
            AuthResult result = await _authService.RegisterAsync(request);
            if (!result.Success)
            {
                ShowRegistrationServiceError(result);
                return;
            }

            if (isPlayer && result.User is not null)
            {
                App.PlayerContent.RegisterPlayerProfile(result.User.Id, fullName,
                    RegistrationLevels[Math.Max(0, RegisterLevelComboBox.SelectedIndex)],
                    RegisterClubTextBox.Text ?? string.Empty,
                    RegistrationPositions[Math.Max(0, RegisterPositionComboBox.SelectedIndex)],
                    playerBirthDate);
            }

            RegisterPasswordBox.Password = string.Empty;
            RegisterConfirmPasswordBox.Password = string.Empty;
            ShowRegisterMessage(isPlayer
                ? "Compte créé. Un modérateur doit confirmer votre fiche joueur avant votre première connexion."
                : "Account created. It is pending validation; return to sign in when it is activated.", true);
        }
        catch
        {
            ShowRegisterMessage("Registration is unavailable. Please try again later.", false);
        }
        finally
        {
            _registerInProgress = false;
            RegisterButton.IsEnabled = true;
            RegisterProgressRing.IsActive = false;
            RegisterProgressRing.Visibility = Visibility.Collapsed;
        }
    }

    private void ShowRegisterMessage(string message, bool success)
    {
        RegisterInfoBar.Message = message;
        RegisterInfoBar.Severity = success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        RegisterInfoBar.IsOpen = true;
    }

    private void ShowRegistrationServiceError(AuthResult result)
    {
        switch (result.ErrorCode)
        {
            case AuthService.ErrEmailExists:
                SetValidation(RegisterEmailValidation, false, "Cette adresse email est deja utilisee.");
                break;
            case AuthService.ErrInvalidEmail:
                SetValidation(RegisterEmailValidation, false, "Saisissez une adresse email valide.");
                break;
            case AuthService.ErrPasswordWeak:
                SetValidation(RegisterPasswordValidation, false, PasswordPolicyMessage);
                break;
            case AuthService.ErrPasswordMismatch:
                SetValidation(RegisterConfirmValidation, false, "Les deux mots de passe ne correspondent pas.");
                break;
            case AuthService.ErrInvalidName:
                SetValidation(RegisterNameValidation, false, "Le nom complet doit contenir entre 2 et 100 caracteres.");
                break;
            case AuthService.ErrRoleNotAllowed:
                SetValidation(RegisterRoleValidation, false, "Selectionnez un type de compte autorise.");
                break;
            default:
                ShowRegisterMessage("Nous ne pouvons pas creer ce compte pour le moment.", false);
                break;
        }
    }

    private bool ValidateLoginFields(string email, string password)
    {
        bool emailValid = IsValidEmail(email);
        bool passwordValid = !string.IsNullOrWhiteSpace(password);
        SetValidation(LoginEmailValidation, emailValid, "Saisissez une adresse email valide.");
        SetValidation(LoginPasswordValidation, passwordValid, "Saisissez votre mot de passe.");
        return emailValid && passwordValid;
    }

    private bool ValidateRegistrationFields(
        string fullName,
        string email,
        string password,
        string confirmation,
        object? selectedRole,
        out CanonicalUserRole requestedRole)
    {
        requestedRole = default;
        bool nameValid = fullName.Length is >= 2 and <= 100;
        bool emailValid = IsValidEmail(email);
        bool passwordValid = AuthService.IsPasswordStrong(password);
        bool confirmationValid = !string.IsNullOrEmpty(confirmation) && password == confirmation;
        bool roleValid = selectedRole is CanonicalUserRole role && PublicRegistrationRoles.Contains(role);
        if (roleValid)
            requestedRole = (CanonicalUserRole)selectedRole!;

        SetValidation(RegisterNameValidation, nameValid, "Le nom complet est obligatoire (2 a 100 caracteres).");
        SetValidation(RegisterEmailValidation, emailValid, "Saisissez une adresse email valide.");
        SetValidation(RegisterPasswordValidation, passwordValid, PasswordPolicyMessage);
        SetValidation(RegisterConfirmValidation, confirmationValid, "Les deux mots de passe ne correspondent pas.");
        SetValidation(RegisterRoleValidation, roleValid, "Selectionnez un type de compte autorise.");
        return nameValid && emailValid && passwordValid && confirmationValid && roleValid;
    }

    private static bool IsValidEmail(string email)
        => email.Length <= 254 && EmailPattern.IsMatch(email);

    private static void SetValidation(TextBlock target, bool valid, string invalidMessage)
    {
        target.Text = valid ? "OK" : invalidMessage;
        target.Foreground = new SolidColorBrush(valid ? Colors.LightGreen : Colors.OrangeRed);
        target.Visibility = Visibility.Visible;
    }

    private static string GetLoginMessage(AuthResult result)
        => result.ErrorCode switch
        {
            AuthService.ErrAccountPending => "Votre compte est en attente de validation.",
            AuthService.ErrAccountSuspended => "Ce compte est actuellement indisponible.",
            _ => "Email ou mot de passe incorrect."
        };

    private const string PasswordPolicyMessage =
        "8 a 128 caracteres, avec une majuscule, une minuscule et un chiffre.";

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
        if (_isSelectingStart || !_sessionService.IsAuthenticated || !_navigationAvailable)
            return;
        if (args.IsSettingsSelected)
        {
            _navigationService.NavigateTo("Settings");
            return;
        }
        if (args.SelectedItem is NavigationViewItem item && item.Tag is string routeKey)
            _navigationService.NavigateTo(routeKey);
    }

    /// <summary>Ouvre un module du menu (sélectionne l'entrée, ce qui déclenche la navigation).</summary>
    public bool OpenRoute(string routeKey)
    {
        foreach (object menuItem in NavView.MenuItems.Concat(NavView.FooterMenuItems))
        {
            if (menuItem is NavigationViewItem item && item.Tag is string key &&
                string.Equals(key, routeKey, StringComparison.OrdinalIgnoreCase))
            {
                NavView.SelectedItem = item;
                return true;
            }
        }
        return _navigationService.NavigateTo(routeKey);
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

    private void NavigateToSavedStartPage(UserDto user)
    {
        string startKey = "Home";
        try
        {
            startKey = App.Settings.Get(user.Id).StartPage;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[DIAG AuthShell] Préférence de démarrage indisponible : {ex.Message}");
        }

        foreach (object menuItem in NavView.MenuItems)
        {
            if (menuItem is NavigationViewItem item &&
                item.Tag is string routeKey &&
                string.Equals(routeKey, startKey, StringComparison.OrdinalIgnoreCase))
            {
                _isSelectingStart = true;
                try { NavView.SelectedItem = item; }
                finally { _isSelectingStart = false; }
                if (_navigationService.NavigateTo(routeKey))
                    return;
            }
        }

        SelectHomeMenuItem();
        _navigationService.NavigateTo("Home");
    }

    internal static bool TryMapNavigationRole(CanonicalUserRole role, out LegacyUserRole legacy)
    {
        legacy = role switch
        {
            CanonicalUserRole.Scout => LegacyUserRole.Scout,
            CanonicalUserRole.VideoAnalyst => LegacyUserRole.VideoAnalyst,
            CanonicalUserRole.Manager => LegacyUserRole.Manager,
            CanonicalUserRole.Player => LegacyUserRole.Player,
            CanonicalUserRole.DataModerator => LegacyUserRole.DataModerator,
            CanonicalUserRole.SystemAdmin => LegacyUserRole.SystemAdmin,
            CanonicalUserRole.Analyst => LegacyUserRole.Analyst,
            CanonicalUserRole.Admin => LegacyUserRole.Admin,
            _ => (LegacyUserRole)(-1)
        };
        return Enum.IsDefined(legacy);
    }
}
