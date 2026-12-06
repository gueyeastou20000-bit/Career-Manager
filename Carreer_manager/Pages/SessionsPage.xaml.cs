using Carreer_manager.Contracts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class SessionsPage : Page
{
    private readonly ISessionService _session;

    public SessionsPage()
    {
        InitializeComponent();
        _session = App.Services.GetRequiredService<ISessionService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await LoadSessionsAsync();
    }

    private async Task LoadSessionsAsync()
    {
        SessionsLoadingRing.IsActive = true;
        SessionsLoadingRing.Visibility = Visibility.Visible;

        try
        {
            var cur = _session.CurrentSession;
            if (cur is not null)
            {
                CurrentSessionDetailsText.Text =
                    $"SessionId : {cur.SessionId}\n" +
                    $"Appareil : {cur.DeviceName}\n" +
                    $"Créée le : {cur.CreatedAt.ToLocalTime():G}\n" +
                    $"Dernière activité : {cur.LastActivityAt.ToLocalTime():G}\n" +
                    $"Expiration : {cur.ExpiresAt.ToLocalTime():G} (temps restant : {cur.RemainingTime:hh\\:mm\\:ss})\n" +
                    $"État : {(cur.IsActive ? "Active" : cur.IsExpired ? "Expirée" : "Révoquée")}";
            }
            else
            {
                CurrentSessionDetailsText.Text = "Aucune session active.";
            }

            if (_session.CurrentUser is not null)
            {
                var list = await _session.GetUserSessionsAsync(_session.CurrentUser.Id);
                SessionsListView.ItemsSource = list;
                EmptySessionsText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            else
            {
                SessionsListView.ItemsSource = null;
                EmptySessionsText.Visibility = Visibility.Visible;
            }
        }
        finally
        {
            SessionsLoadingRing.IsActive = false;
            SessionsLoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private async void RenewSession_Click(object sender, RoutedEventArgs e)
    {
        var renewed = await _session.RenewSessionAsync();
        SessionInfoBar.Severity = renewed is not null ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        SessionInfoBar.Title = renewed is not null ? "Session renouvelée" : "Renouvellement impossible";
        SessionInfoBar.Message = renewed is not null
            ? $"Nouvelle expiration : {renewed.ExpiresAt.ToLocalTime():G}"
            : "La session courante n'est plus valide.";
        SessionInfoBar.IsOpen = true;
        await LoadSessionsAsync();
    }

    private async void ValidateSession_Click(object sender, RoutedEventArgs e)
    {
        bool valid = await _session.ValidateCurrentSessionAsync();
        SessionInfoBar.Severity = valid ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        SessionInfoBar.Title = valid ? "Session valide en base" : "Session invalide";
        SessionInfoBar.Message = valid
            ? "La session et le statut du compte sont actifs en base SQLite."
            : "La session a expiré ou le compte a été désactivé.";
        SessionInfoBar.IsOpen = true;
        await LoadSessionsAsync();
    }

    private async void EndSession_Click(object sender, RoutedEventArgs e)
    {
        await _session.EndSessionAsync();
    }

    private async void RefreshSessions_Click(object sender, RoutedEventArgs e)
        => await LoadSessionsAsync();

    private async void RevokeSession_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is Guid sessionId)
        {
            bool revoked = await _session.RevokeSessionAsync(sessionId);
            SessionInfoBar.Severity = revoked ? InfoBarSeverity.Informational : InfoBarSeverity.Warning;
            SessionInfoBar.Title = revoked ? "Session révoquée" : "Session déjà inactive";
            SessionInfoBar.Message = $"Session {sessionId}";
            SessionInfoBar.IsOpen = true;
            await LoadSessionsAsync();
        }
    }
}
