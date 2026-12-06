using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class UsersAdminPage : Page
{
    private readonly IAccountService _accounts;
    private readonly IClubService _clubs;

    private IReadOnlyList<UserDto> _allUsers = Array.Empty<UserDto>();
    private IReadOnlyList<ClubDto> _allClubs = Array.Empty<ClubDto>();
    private UserDto? _selectedUser;
    private bool _suppressFilters;

    public UsersAdminPage()
    {
        InitializeComponent();
        _accounts = App.Services.GetRequiredService<IAccountService>();
        _clubs = App.Services.GetRequiredService<IClubService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        _suppressFilters = true;
        StatusFilterBox.ItemsSource = new[] { "Tous les statuts", "PendingValidation", "Active", "Suspended" };
        StatusFilterBox.SelectedIndex = 0;
        AssignRoleBox.ItemsSource = Enum.GetValues<UserRole>();
        _suppressFilters = false;

        await LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        UsersLoadingRing.IsActive = true;
        UsersLoadingRing.Visibility = Visibility.Visible;

        try
        {
            _allUsers = await _accounts.GetAllUsersAsync();
            _allClubs = await _clubs.GetAllAsync();

            var orgItems = new List<string> { "(Aucune organisation)" };
            orgItems.AddRange(_allClubs.Select(c => c.Name));
            AssignOrgBox.ItemsSource = orgItems;
            AssignOrgBox.SelectedIndex = 0;

            ApplyFilter();
        }
        finally
        {
            UsersLoadingRing.IsActive = false;
            UsersLoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private void ApplyFilter()
    {
        IEnumerable<UserDto> filtered = _allUsers;

        if (StatusFilterBox.SelectedIndex > 0)
        {
            var status = (AccountStatus)(StatusFilterBox.SelectedIndex - 1);
            filtered = filtered.Where(u => u.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(UserSearchBox.Text))
        {
            var q = UserSearchBox.Text.Trim();
            filtered = filtered.Where(u =>
                u.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                u.Email.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        var list = filtered.ToArray();
        UsersListView.ItemsSource = list;
        UsersEmptyText.Visibility = list.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Filter_Changed(object sender, TextChangedEventArgs e)
    {
        if (!_suppressFilters) ApplyFilter();
    }

    private void StatusFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressFilters) ApplyFilter();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadDataAsync();

    private async void UsersListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (UsersListView.SelectedItem is not UserDto user) return;
        await SelectUserAsync(user);
    }

    private async Task SelectUserAsync(UserDto user)
    {
        _selectedUser = user;
        UserDetailCard.Visibility = Visibility.Visible;
        SelectedUserTitle.Text = user.FullName;
        SelectedUserMetaText.Text =
            $"ID : {user.Id}\n" +
            $"Email : {user.Email}\n" +
            $"Rôle : {user.Role} · Statut : {user.Status}\n" +
            $"OrganisationId : {(user.OrganizationId?.ToString() ?? "Aucune")}";

        AssignRoleBox.SelectedItem = user.Role;

        int orgIdx = 0;
        if (user.OrganizationId.HasValue)
        {
            for (int i = 0; i < _allClubs.Count; i++)
            {
                if (_allClubs[i].Id == user.OrganizationId.Value) { orgIdx = i + 1; break; }
            }
        }
        AssignOrgBox.SelectedIndex = orgIdx;

        UserClubsListView.ItemsSource = await _accounts.GetUserClubsAsync(user.Id);
    }

    private async void ActivateUser_Click(object sender, RoutedEventArgs e) => await ChangeStatusAsync(AccountStatus.Active);
    private async void PendingUser_Click(object sender, RoutedEventArgs e) => await ChangeStatusAsync(AccountStatus.PendingValidation);
    private async void SuspendUser_Click(object sender, RoutedEventArgs e) => await ChangeStatusAsync(AccountStatus.Suspended);

    private async Task ChangeStatusAsync(AccountStatus status)
    {
        if (_selectedUser is null) return;
        var res = await _accounts.UpdateAccountStatusAsync(_selectedUser.Id, status);
        ShowResult(res.Success, res.ErrorCode, res.Message);
        if (res.Success && res.Data is not null)
        {
            await LoadDataAsync();
            await SelectUserAsync(res.Data);
        }
    }

    private async void ApplyRole_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedUser is null || AssignRoleBox.SelectedItem is not UserRole role) return;
        var res = await _accounts.AssignRoleAsync(_selectedUser.Id, role);
        ShowResult(res.Success, res.ErrorCode, res.Message);
        if (res.Success && res.Data is not null)
        {
            await LoadDataAsync();
            await SelectUserAsync(res.Data);
        }
    }

    private async void ApplyOrg_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedUser is null) return;
        Guid? clubId = null;
        if (AssignOrgBox.SelectedIndex > 0 && AssignOrgBox.SelectedIndex - 1 < _allClubs.Count)
        {
            clubId = _allClubs[AssignOrgBox.SelectedIndex - 1].Id;
        }

        var res = await _accounts.SetPrimaryOrganizationAsync(_selectedUser.Id, clubId);
        ShowResult(res.Success, res.ErrorCode, res.Message);
        if (res.Success)
        {
            await LoadDataAsync();
            var refreshed = await _accounts.GetByIdAsync(_selectedUser.Id);
            if (refreshed is not null) await SelectUserAsync(refreshed);
        }
    }

    private async void RemoveUserClub_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedUser is null || sender is not Button btn || btn.Tag is not Guid clubId) return;
        await _accounts.RemoveClubMembershipAsync(_selectedUser.Id, clubId);
        UserClubsListView.ItemsSource = await _accounts.GetUserClubsAsync(_selectedUser.Id);
    }

    private void ShowResult(bool success, string? code, string? message)
    {
        AdminInfoBar.Severity = success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        AdminInfoBar.Title = success ? "Mise à jour effectuée" : $"Erreur ({code})";
        AdminInfoBar.Message = message ?? string.Empty;
        AdminInfoBar.IsOpen = true;
    }

    internal void SelectFirstUserForCapture()
    {
        if (UsersListView.Items.Count > 0) UsersListView.SelectedIndex = 0;
    }
}
