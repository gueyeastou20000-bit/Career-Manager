using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class CompetitionsPage : Page
{
    private readonly ILeagueCompetitionService _service;
    private readonly IClubService _clubs;
    private readonly ISessionService _session;

    private IReadOnlyList<LeagueDto> _allLeagues = Array.Empty<LeagueDto>();
    private IReadOnlyList<ClubDto> _allClubs = Array.Empty<ClubDto>();
    private Guid? _editingCompId;
    private Guid? _editingLeagueId;
    private bool _suppressFilters;

    public CompetitionsPage()
    {
        InitializeComponent();
        _service = App.Services.GetRequiredService<ILeagueCompetitionService>();
        _clubs = App.Services.GetRequiredService<IClubService>();
        _session = App.Services.GetRequiredService<ISessionService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        ApplyPermissions();
        InitEnums();
        await LoadAllDataAsync();
    }

    private void ApplyPermissions()
    {
        bool canManage = _session.CurrentRole is UserRole.Admin or UserRole.SystemAdmin or UserRole.DataModerator;
        SaveCompBtn.IsEnabled = canManage;
        SaveLeagueBtn.IsEnabled = canManage;
        AssignClubBtn.IsEnabled = canManage;
    }

    private void InitEnums()
    {
        _suppressFilters = true;
        try
        {
            var typeFilters = new List<string> { "Tous les types" };
            typeFilters.AddRange(Enum.GetNames<CompetitionType>());
            TypeFilterBox.ItemsSource = typeFilters;
            TypeFilterBox.SelectedIndex = 0;

            CompTypeBox.ItemsSource = Enum.GetValues<CompetitionType>();
            CompTypeBox.SelectedIndex = 0;
        }
        finally
        {
            _suppressFilters = false;
        }
    }

    private async Task LoadAllDataAsync()
    {
        CompLoadingRing.IsActive = true;
        CompLoadingRing.Visibility = Visibility.Visible;

        try
        {
            _allLeagues = await _service.GetLeaguesAsync(SearchBox.Text);
            _allClubs = await _clubs.GetAllAsync();

            _suppressFilters = true;
            var leagueFilters = new List<string> { "Toutes les ligues" };
            leagueFilters.AddRange(_allLeagues.Select(l => l.Name));
            LeagueFilterBox.ItemsSource = leagueFilters;
            LeagueFilterBox.SelectedIndex = 0;

            var formLeagues = new List<string> { "(Aucune ligue)" };
            formLeagues.AddRange(_allLeagues.Select(l => l.Name));
            CompLeagueBox.ItemsSource = formLeagues;
            CompLeagueBox.SelectedIndex = 0;

            AssignClubBox.ItemsSource = _allClubs;
            AssignClubBox.DisplayMemberPath = "Name";
            if (_allClubs.Count > 0) AssignClubBox.SelectedIndex = 0;
            _suppressFilters = false;

            LeaguesListView.ItemsSource = _allLeagues;
            LeaguesEmptyPanel.Visibility = _allLeagues.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

            await FilterCompetitionsAsync();
        }
        finally
        {
            CompLoadingRing.IsActive = false;
            CompLoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private async Task FilterCompetitionsAsync()
    {
        Guid? leagueId = null;
        if (LeagueFilterBox.SelectedIndex > 0 && LeagueFilterBox.SelectedIndex - 1 < _allLeagues.Count)
        {
            leagueId = _allLeagues[LeagueFilterBox.SelectedIndex - 1].Id;
        }

        CompetitionType? type = null;
        if (TypeFilterBox.SelectedIndex > 0)
        {
            type = (CompetitionType)(TypeFilterBox.SelectedIndex - 1);
        }

        var list = await _service.GetCompetitionsAsync(SearchBox.Text, leagueId, type);
        CompetitionsListView.ItemsSource = list;
        CompEmptyPanel.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ShowCompetitionsTab_Click(object sender, RoutedEventArgs e)
    {
        CompetitionsSectionGrid.Visibility = Visibility.Visible;
        LeaguesSectionGrid.Visibility = Visibility.Collapsed;
        TabCompetitionsBtn.Style = (Style)Application.Current.Resources["CM.PrimaryButton"];
        TabLeaguesBtn.Style = (Style)Application.Current.Resources["CM.SecondaryButton"];
    }

    private void ShowLeaguesTab_Click(object sender, RoutedEventArgs e)
    {
        CompetitionsSectionGrid.Visibility = Visibility.Collapsed;
        LeaguesSectionGrid.Visibility = Visibility.Visible;
        TabCompetitionsBtn.Style = (Style)Application.Current.Resources["CM.SecondaryButton"];
        TabLeaguesBtn.Style = (Style)Application.Current.Resources["CM.PrimaryButton"];
    }

    private async void Filter_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressFilters) return;
        _allLeagues = await _service.GetLeaguesAsync(SearchBox.Text);
        LeaguesListView.ItemsSource = _allLeagues;
        LeaguesEmptyPanel.Visibility = _allLeagues.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        await FilterCompetitionsAsync();
    }

    private async void ComboFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (!_suppressFilters) await FilterCompetitionsAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAllDataAsync();

    private async void ResetFilters_Click(object sender, RoutedEventArgs e)
    {
        _suppressFilters = true;
        SearchBox.Text = string.Empty;
        LeagueFilterBox.SelectedIndex = 0;
        TypeFilterBox.SelectedIndex = 0;
        _suppressFilters = false;
        await LoadAllDataAsync();
    }

    private async void CompetitionsListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (CompetitionsListView.SelectedItem is not CompetitionDto cp) return;

        _editingCompId = cp.Id;
        CompFormTitle.Text = $"Modifier : {cp.Name}";
        CompNameBox.Text = cp.Name;
        CompSeasonBox.Text = cp.Season;
        CompCountryBox.Text = cp.Country;
        CompTypeBox.SelectedItem = cp.Type;
        CompStartBox.Text = cp.StartDate?.ToString("yyyy-MM-dd") ?? string.Empty;
        CompEndBox.Text = cp.EndDate?.ToString("yyyy-MM-dd") ?? string.Empty;
        CompIsActiveCheck.IsChecked = cp.IsActive;

        int lIdx = 0;
        if (cp.LeagueId.HasValue)
        {
            for (int i = 0; i < _allLeagues.Count; i++)
            {
                if (_allLeagues[i].Id == cp.LeagueId.Value) { lIdx = i + 1; break; }
            }
        }
        CompLeagueBox.SelectedIndex = lIdx;

        bool canManage = _session.CurrentRole is UserRole.Admin or UserRole.SystemAdmin or UserRole.DataModerator;
        DeleteCompBtn.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;

        CompClubsPanel.Visibility = Visibility.Visible;
        CompClubsListView.ItemsSource = await _service.GetClubsInCompetitionAsync(cp.Id);
    }

    private void NewCompetition_Click(object sender, RoutedEventArgs e)
    {
        _editingCompId = null;
        CompetitionsListView.SelectedItem = null;
        CompFormTitle.Text = "Créer une compétition";
        CompNameBox.Text = string.Empty;
        CompSeasonBox.Text = "2025-2026";
        CompCountryBox.Text = string.Empty;
        CompStartBox.Text = string.Empty;
        CompEndBox.Text = string.Empty;
        CompIsActiveCheck.IsChecked = true;
        CompLeagueBox.SelectedIndex = 0;
        DeleteCompBtn.Visibility = Visibility.Collapsed;
        CompClubsPanel.Visibility = Visibility.Collapsed;
        CompFormInfoBar.IsOpen = false;
    }

    private async void SaveCompetition_Click(object sender, RoutedEventArgs e)
    {
        DateOnly? start = null;
        if (!string.IsNullOrWhiteSpace(CompStartBox.Text))
        {
            if (!DateOnly.TryParse(CompStartBox.Text.Trim(), out var parsedStart))
            {
                ShowCompError("INVALID_DATE", "Date de début invalide (format attendu : YYYY-MM-DD).");
                return;
            }
            start = parsedStart;
        }

        DateOnly? end = null;
        if (!string.IsNullOrWhiteSpace(CompEndBox.Text))
        {
            if (!DateOnly.TryParse(CompEndBox.Text.Trim(), out var parsedEnd))
            {
                ShowCompError("INVALID_DATE", "Date de fin invalide (format attendu : YYYY-MM-DD).");
                return;
            }
            end = parsedEnd;
        }

        Guid? leagueId = null;
        if (CompLeagueBox.SelectedIndex > 0 && CompLeagueBox.SelectedIndex - 1 < _allLeagues.Count)
        {
            leagueId = _allLeagues[CompLeagueBox.SelectedIndex - 1].Id;
        }

        var req = new SaveCompetitionRequest(
            Name: CompNameBox.Text ?? string.Empty,
            Season: CompSeasonBox.Text ?? string.Empty,
            Type: CompTypeBox.SelectedItem is CompetitionType t ? t : CompetitionType.League,
            Country: CompCountryBox.Text ?? string.Empty,
            LeagueId: leagueId,
            StartDate: start,
            EndDate: end,
            IsActive: CompIsActiveCheck.IsChecked ?? true);

        var res = _editingCompId.HasValue
            ? await _service.UpdateCompetitionAsync(_editingCompId.Value, req)
            : await _service.CreateCompetitionAsync(req);

        CompFormInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        CompFormInfoBar.Title = res.Success ? "Opération réussie" : $"Erreur ({res.ErrorCode})";
        CompFormInfoBar.Message = res.Message ?? string.Empty;
        CompFormInfoBar.IsOpen = true;

        if (res.Success) await LoadAllDataAsync();
    }

    private async void DeleteCompetition_Click(object sender, RoutedEventArgs e)
    {
        if (!_editingCompId.HasValue) return;
        var res = await _service.DeleteCompetitionAsync(_editingCompId.Value);
        if (res.Success)
        {
            NewCompetition_Click(sender, e);
            await LoadAllDataAsync();
        }
    }

    private async void AssignClubToCompetition_Click(object sender, RoutedEventArgs e)
    {
        if (!_editingCompId.HasValue || AssignClubBox.SelectedItem is not ClubDto club) return;
        await _service.AssignClubToCompetitionAsync(_editingCompId.Value, club.Id);
        CompClubsListView.ItemsSource = await _service.GetClubsInCompetitionAsync(_editingCompId.Value);
        await FilterCompetitionsAsync();
    }

    private async void RemoveClubFromCompetition_Click(object sender, RoutedEventArgs e)
    {
        if (!_editingCompId.HasValue || sender is not Button btn || btn.Tag is not Guid clubId) return;
        await _service.RemoveClubFromCompetitionAsync(_editingCompId.Value, clubId);
        CompClubsListView.ItemsSource = await _service.GetClubsInCompetitionAsync(_editingCompId.Value);
        await FilterCompetitionsAsync();
    }

    private void LeaguesListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (LeaguesListView.SelectedItem is not LeagueDto league) return;
        _editingLeagueId = league.Id;
        LeagueFormTitle.Text = $"Modifier : {league.Name}";
        LeagueNameBox.Text = league.Name;
        LeagueCountryBox.Text = league.Country;
        LeagueTierBox.Value = league.Tier;

        bool canManage = _session.CurrentRole is UserRole.Admin or UserRole.SystemAdmin or UserRole.DataModerator;
        DeleteLeagueBtn.Visibility = canManage ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NewLeague_Click(object sender, RoutedEventArgs e)
    {
        _editingLeagueId = null;
        LeaguesListView.SelectedItem = null;
        LeagueFormTitle.Text = "Créer une ligue";
        LeagueNameBox.Text = string.Empty;
        LeagueCountryBox.Text = string.Empty;
        LeagueTierBox.Value = 1;
        DeleteLeagueBtn.Visibility = Visibility.Collapsed;
        LeagueFormInfoBar.IsOpen = false;
    }

    private async void SaveLeague_Click(object sender, RoutedEventArgs e)
    {
        var req = new SaveLeagueRequest(
            Name: LeagueNameBox.Text ?? string.Empty,
            Country: LeagueCountryBox.Text ?? string.Empty,
            Tier: (int)Math.Round(LeagueTierBox.Value));

        var res = _editingLeagueId.HasValue
            ? await _service.UpdateLeagueAsync(_editingLeagueId.Value, req)
            : await _service.CreateLeagueAsync(req);

        LeagueFormInfoBar.Severity = res.Success ? InfoBarSeverity.Success : InfoBarSeverity.Error;
        LeagueFormInfoBar.Title = res.Success ? "Ligue enregistrée" : $"Erreur ({res.ErrorCode})";
        LeagueFormInfoBar.Message = res.Message ?? string.Empty;
        LeagueFormInfoBar.IsOpen = true;

        if (res.Success) await LoadAllDataAsync();
    }

    private async void DeleteLeague_Click(object sender, RoutedEventArgs e)
    {
        if (!_editingLeagueId.HasValue) return;
        var res = await _service.DeleteLeagueAsync(_editingLeagueId.Value);
        if (res.Success)
        {
            NewLeague_Click(sender, e);
            await LoadAllDataAsync();
        }
    }

    private void ShowCompError(string code, string message)
    {
        CompFormInfoBar.Severity = InfoBarSeverity.Error;
        CompFormInfoBar.Title = $"Erreur ({code})";
        CompFormInfoBar.Message = message;
        CompFormInfoBar.IsOpen = true;
    }

    internal void SelectFirstCompetitionForCapture()
    {
        if (CompetitionsListView.Items.Count > 0) CompetitionsListView.SelectedIndex = 0;
    }

    internal void SwitchToLeaguesTabForCapture()
    {
        ShowLeaguesTab_Click(this, new RoutedEventArgs());
        if (LeaguesListView.Items.Count > 0) LeaguesListView.SelectedIndex = 0;
    }
}
