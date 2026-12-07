using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

/// <summary>
/// Gestion des comptes (rôles DataModerator et SystemAdmin, cf. NavigationCatalog).
/// Les rôles sont affichés ; seul le statut du compte est modifiable ici.
/// </summary>
public sealed partial class UsersRolesPage : Page
{
    private IReadOnlyList<User> _users = Array.Empty<User>();
    private bool _initializing;

    public UsersRolesPage()
    {
        InitializeComponent();
        _initializing = true;
        StatusFilter.Items.Add("Tous");
        foreach (AccountStatus status in Enum.GetValues<AccountStatus>())
            StatusFilter.Items.Add(StatusLabel(status));
        StatusFilter.SelectedIndex = 0;
        _initializing = false;
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await ReloadAsync();
    }

    private async Task ReloadAsync(Guid? keepSelection = null)
    {
        try
        {
            _users = await App.Users.GetAllAsync();
            ApplyFilter(keepSelection);
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, $"Impossible de charger les utilisateurs : {ex.Message}");
        }
    }

    private void OnFilterChanged(object sender, object e)
    {
        if (!_initializing)
            ApplyFilter(null);
    }

    private void ApplyFilter(Guid? keepSelection)
    {
        string query = SearchBox.Text.Trim();
        AccountStatus[] statuses = Enum.GetValues<AccountStatus>();
        AccountStatus? status = StatusFilter.SelectedIndex > 0 ? statuses[StatusFilter.SelectedIndex - 1] : null;

        var items = _users
            .Where(u => status is null || u.Status == status)
            .Where(u => query.Length == 0
                || u.FullName.Contains(query, StringComparison.CurrentCultureIgnoreCase)
                || u.Email.Contains(query, StringComparison.OrdinalIgnoreCase))
            .OrderBy(u => u.FullName, StringComparer.CurrentCultureIgnoreCase)
            .Select(u => new UserItem(u.Id, u.FullName, u.Email, RoleLabel(u.Role), StatusLabel(u.Status)))
            .ToArray();

        CountText.Text = $"COMPTES ({items.Length})";
        UserList.ItemsSource = items;
        if (keepSelection is Guid id)
            UserList.SelectedItem = items.FirstOrDefault(i => i.Id == id);
        UpdateButtons();
    }

    private void OnUserSelected(object sender, SelectionChangedEventArgs e) => UpdateButtons();

    private void UpdateButtons()
    {
        User? user = SelectedUser();
        bool isSelf = user is not null && user.Id == App.SessionService.CurrentUser?.Id;
        ActivateButton.IsEnabled = user is not null && !isSelf && user.Status != AccountStatus.Active;
        SuspendButton.IsEnabled = user is not null && !isSelf && user.Status != AccountStatus.Suspended;
    }

    private User? SelectedUser() =>
        UserList.SelectedItem is UserItem item ? _users.FirstOrDefault(u => u.Id == item.Id) : null;

    private async void OnActivateClick(object sender, RoutedEventArgs e) => await SetStatusAsync(AccountStatus.Active);
    private async void OnSuspendClick(object sender, RoutedEventArgs e) => await SetStatusAsync(AccountStatus.Suspended);

    private async Task SetStatusAsync(AccountStatus status)
    {
        User? user = SelectedUser();
        if (user is null || user.Id == App.SessionService.CurrentUser?.Id)
            return;
        try
        {
            await App.Users.UpdateStatusAsync(user.Id, status);
            ShowMessage(InfoBarSeverity.Success, $"{user.FullName} : compte {StatusLabel(status).ToLowerInvariant()}.");
            await ReloadAsync(user.Id);
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, $"Mise à jour impossible : {ex.Message}");
        }
    }

    private static string StatusLabel(AccountStatus status) => status switch
    {
        AccountStatus.PendingValidation => "En attente",
        AccountStatus.Active => "Actif",
        AccountStatus.Suspended => "Suspendu",
        _ => status.ToString()
    };

    private static string RoleLabel(UserRole role) => role switch
    {
        UserRole.Player => "Joueur",
        UserRole.Scout => "Scout",
        UserRole.Manager => "Manager",
        UserRole.Analyst => "Analyste",
        UserRole.VideoAnalyst => "Analyste vidéo",
        UserRole.DataModerator => "Modérateur de données",
        UserRole.Admin => "Administrateur",
        UserRole.SystemAdmin => "Administrateur système",
        _ => role.ToString()
    };

    private void ShowMessage(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }

    public sealed record UserItem(Guid Id, string Name, string Email, string Role, string Status);
}
