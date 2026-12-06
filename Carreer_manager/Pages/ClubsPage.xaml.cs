using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class ClubsPage : Page
{
    private readonly IClubService _clubs;
    private readonly ILeagueCompetitionService _leagues;
    private readonly ISessionService _session;

    private IReadOnlyList<LeagueDto> _allLeagues = Array.Empty<LeagueDto>();
    private Guid? _editingClubId;
    private bool _suppressFilters;

    public ClubsPage()
    {
        InitializeComponent();
        _clubs = App.Services.GetRequiredService<IClubService>();
        _leagues = App.Services.GetRequiredService<ILeagueCompetitionService>();
        _session = App.Services.GetRequiredService<ISessionService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ApplyPermissions();
        await LoadLeaguesAsync();
        await LoadClubsAsync();
    }

    private void ApplyPermissions()
    {
        bool canManage = _session.CurrentRole is UserRole.Admin or UserRole.SystemAdmin or UserRole.DataModerator;
        SaveClubBtn.IsEnabled = canManage;
        NewClubBtn.IsEnabled = canManage;
        if (!canManage)
        {
            ClubFormInfoBar.Severity = InfoBarSeverity.Informational;
            ClubFormInfoBar.Title = "Mode lecture seule";
            ClubFormInfoBar.Message = "Seuls les rôles Admin, SystemAdmin et DataModerator peuvent créer ou modifier des clubs.";
            ClubFormInfoBar.IsOpen = true;
        }
    }

    private async Task LoadLeaguesAsync()
    {
        _suppressFilters = true;
        try
        {
            _allLeagues = await _leagues.GetLeaguesAsync();

            var filterItems = new List<string> { "Toutes les ligues" };
            filterItems.AddRange(_allLeagues.Select(l => $"{l.Name} ({l.Country})"));
            LeagueFilterBox.ItemsSource = filterItems;
            LeagueFilterBox.SelectedIndex = 0;

            var formItems = new List<string> { "(Aucune ligue)" };
            formItems.AddRange(_allLeagues.Select(l => l.Name));
            ClubLeagueBox.ItemsSource = formItems;
            ClubLeagueBox.SelectedIndex = 0;
        }
        finally
        {
            _suppressFilters = false;
        }
    }

    private async Task LoadClubsAsync()
    {
        ClubsLoadingRing.IsActive = true;
        ClubsLoadingRing.Visibility = Visibility.Visible;
        ClubsEmptyPanel.Visibility = Visibility.Collapsed;

        try
        {
            Guid? leagueId = null;
            int idx = LeagueFilterBox.SelectedIndex;
            if (idx > 0 && idx - 1 < _allLeagues.Count)
            {
                leagueId = _allLeagues[idx - 1].Id;
            }

            var list = await _clubs.SearchAsync(SearchBox.Text, leagueId);
            ClubsListView.ItemsSource = list;
            ClubsEmptyPanel.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            ClubsLoadingRing.IsActive = false;
            ClubsLoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private async void Filter_Changed(object sender, TextChangedEventArgs e)
    {
        if (!_suppressFilters) await LoadClubsAsync();
    }

    private async void LeagueFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressFilters) await LoadClubsAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadClubsAsync();

    private async void ResetFilters_Click(object sender, RoutedEventArgs e)
    {
        _suppressFilters = true;
        SearchBox.Text = string.Empty;
        LeagueFilterBox.SelectedIndex = 0;
        _suppressFilters = false;
        await LoadClubsAsync();
    }

    private void ClubsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ClubsListView.SelectedItem is not ClubDto club) return;

        _editingClubId = club.Id;
        ClubFormTitle.Text = $"Modifier : {club.Name}";
        ClubNameBox.Text = club.Name;
        ClubCountryBox.Text = club.Country;
        ClubCityBox.Text = club.City;
        ClubLogoBox.Text = club.LogoPath ?? string.Empty;

        int leagueIdx = 0;
        if (club.LeagueId.HasValue)
        {
            for (int i = 0; i < _allLeagues.Count; i++)
            {
                if (_allLeagues[i].Id == club.LeagueId.Value)
                {
                    leagueIdx = i + 1;
                    break;
                }
            }
        }
        ClubLeagueBox.SelectedIndex = leagueIdx;

        bool canManage = _session.CurrentRole is UserRole.Admin or UserRole.SystemAdmin or UserRole.DataModerator;
        DeleteClubBtn.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NewClub_Click(object sender, RoutedEventArgs e)
    {
        _editingClubId = null;
        ClubsListView.SelectedItem = null;
        ClubFormTitle.Text = "Créer un club";
        ClubNameBox.Text = string.Empty;
        ClubCountryBox.Text = string.Empty;
        ClubCityBox.Text = string.Empty;
        ClubLogoBox.Text = string.Empty;
        ClubLeagueBox.SelectedIndex = 0;
        DeleteClubBtn.Visibility = Visibility.Collapsed;
        ClubFormInfoBar.IsOpen = false;
    }

    private async void SaveClub_Click(object sender, RoutedEventArgs e)
    {
        Guid? leagueId = null;
        int idx = ClubLeagueBox.SelectedIndex;
        if (idx > 0 && idx - 1 < _allLeagues.Count)
        {
            leagueId = _allLeagues[idx - 1].Id;
        }

        var req = new SaveClubRequest(
            Name: ClubNameBox.Text ?? string.Empty,
            Country: ClubCountryBox.Text ?? string.Empty,
            City: ClubCityBox.Text ?? string.Empty,
            LeagueId: leagueId,
            LogoPath: ClubLogoBox.Text);

        var res = _editingClubId.HasValue
            ? await _clubs.UpdateAsync(_editingClubId.Value, req)
            : await _clubs.CreateAsync(req);

        ClubFormInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        ClubFormInfoBar.Title = res.Success ? "Opération réussie" : $"Erreur ({res.ErrorCode})";
        ClubFormInfoBar.Message = res.Message ?? string.Empty;
        ClubFormInfoBar.IsOpen = true;

        if (res.Success)
        {
            await LoadClubsAsync();
            if (!_editingClubId.HasValue)
            {
                NewClub_Click(sender, e);
            }
        }
    }

    private async void DeleteClub_Click(object sender, RoutedEventArgs e)
    {
        if (!_editingClubId.HasValue) return;

        var res = await _clubs.DeleteAsync(_editingClubId.Value);
        ClubFormInfoBar.Severity = res.Success ? InfoBarSeverity.Informational : InfoBarSeverity.Error;
        ClubFormInfoBar.Title = res.Success ? "Club supprimé" : $"Erreur ({res.ErrorCode})";
        ClubFormInfoBar.Message = res.Message ?? string.Empty;
        ClubFormInfoBar.IsOpen = true;

        if (res.Success)
        {
            NewClub_Click(sender, e);
            await LoadClubsAsync();
        }
    }

    internal void SelectFirstClubForCapture()
    {
        if (ClubsListView.Items.Count > 0) ClubsListView.SelectedIndex = 0;
    }

    internal void SetSearchFilterForCapture(string text) => SearchBox.Text = text;

    internal void SetLoadingPreviewForCapture(bool isLoading)
    {
        ClubsLoadingRing.IsActive = isLoading;
        ClubsLoadingRing.Visibility = isLoading ? Visibility.Visible : Visibility.Collapsed;
        ClubsEmptyPanel.Visibility = Visibility.Collapsed;
        ClubsListView.Visibility = isLoading ? Visibility.Collapsed : Visibility.Visible;
    }
}
