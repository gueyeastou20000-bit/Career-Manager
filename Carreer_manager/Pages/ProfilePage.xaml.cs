using Carreer_manager.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class ProfilePage : Page
{
    private readonly ISessionService _session;
    private readonly IAccountService _accounts;
    private readonly IAuthService _auth;
    private readonly IIdentityAccessService _identity;

    public ProfilePage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<ISessionService>();
        _accounts = App.Services.GetRequiredService<IAccountService>();
        _auth = App.Services.GetRequiredService<IAuthService>();
        _identity = App.Services.GetRequiredService<IIdentityAccessService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await LoadProfileAsync();
    }

    private async Task LoadProfileAsync()
    {
        if (_session.CurrentUser is null) return;

        ProfileLoadingRing.IsActive = true;
        ProfileLoadingRing.Visibility = Visibility.Visible;

        try
        {
            var user = await _accounts.GetByIdAsync(_session.CurrentUser.Id) ?? _session.CurrentUser;
            var ctx = await _identity.GetCurrentContextAsync();
            var clubs = await _accounts.GetUserClubsAsync(user.Id);

            UserIdText.Text = $"ID : {user.Id}";
            UserEmailText.Text = $"Email : {user.Email}";
            UserRoleStatusText.Text = $"Rôle : {user.Role} · Statut : {user.Status}";
            UserDatesText.Text = $"Créé le : {user.CreatedAt.ToLocalTime():g} · Dernière connexion : {(user.LastLoginAt?.ToLocalTime().ToString("g") ?? "N/A")}";

            FullNameBox.Text = user.FullName;
            PhotoPathBox.Text = user.PhotoPath ?? string.Empty;

            ScopeDetailsText.Text = ctx.HasGlobalScope
                ? $"Accès global administrateur ({ctx.AttachedClubIds.Count} clubs, {ctx.AccessibleCompetitionIds.Count} compétitions)."
                : $"Périmètre restreint : {ctx.AttachedClubIds.Count} club(s), {ctx.AccessibleLeagueIds.Count} ligue(s), {ctx.AccessibleCompetitionIds.Count} compétition(s).";

            AttachedClubsList.ItemsSource = clubs;
            NoAttachedClubsText.Visibility = clubs.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            ProfileLoadingRing.IsActive = false;
            ProfileLoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private async void SaveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (_session.CurrentUser is null) return;

        ProfileInfoBar.IsOpen = false;
        var res = await _accounts.UpdateProfileAsync(_session.CurrentUser.Id, FullNameBox.Text ?? string.Empty, PhotoPathBox.Text);

        ProfileInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        ProfileInfoBar.Title = res.Success ? "Profil enregistré" : $"Erreur ({res.ErrorCode})";
        ProfileInfoBar.Message = res.Message ?? string.Empty;
        ProfileInfoBar.IsOpen = true;

        if (res.Success && res.Data is not null)
        {
            await _session.ValidateCurrentSessionAsync();
            await LoadProfileAsync();
        }
    }

    private async void ChangePassword_Click(object sender, RoutedEventArgs e)
    {
        if (_session.CurrentUser is null) return;

        PasswordInfoBar.IsOpen = false;
        var res = await _auth.ChangePasswordAsync(
            _session.CurrentUser.Id,
            CurrentPasswordBox.Password ?? string.Empty,
            NewPasswordBox.Password ?? string.Empty,
            ConfirmPasswordBox.Password ?? string.Empty);

        PasswordInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        PasswordInfoBar.Title = res.Success ? "Mot de passe modifié" : $"Erreur ({res.ErrorCode})";
        PasswordInfoBar.Message = res.Message ?? string.Empty;
        PasswordInfoBar.IsOpen = true;

        if (res.Success)
        {
            CurrentPasswordBox.Password = string.Empty;
            NewPasswordBox.Password = string.Empty;
            ConfirmPasswordBox.Password = string.Empty;
        }
    }
}
