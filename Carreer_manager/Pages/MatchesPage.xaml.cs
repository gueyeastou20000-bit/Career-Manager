using Carreer_manager.Components;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

/// <summary>
/// Liste des matchs avec filtres par championnat, saison, club, équipe, date et état.
/// </summary>
public sealed partial class MatchesPage : Page
{
    private const string AllLabel = "Toutes";
    private readonly IMatchService _matches = App.MatchService;
    private IReadOnlyList<CompetitionReference> _competitions = Array.Empty<CompetitionReference>();
    private IReadOnlyList<ClubReference> _clubs = Array.Empty<ClubReference>();

    public MatchesPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadFilters();
        Search();
    }

    private void LoadFilters()
    {
        _competitions = _matches.GetCompetitions();
        _clubs = _matches.GetClubs();

        CompetitionFilter.ItemsSource = _competitions;
        ClubFilter.ItemsSource = _clubs;

        var seasons = new List<string> { AllLabel };
        seasons.AddRange(_matches.GetSeasons());
        SeasonFilter.ItemsSource = seasons;

        var statuses = new List<string> { "Tous" };
        statuses.AddRange(Enum.GetValues<MatchStatus>().Select(MatchLabels.Status));
        StatusFilter.ItemsSource = statuses;
    }

    private MatchSearchCriteria ReadCriteria()
    {
        var criteria = new MatchSearchCriteria
        {
            CompetitionId = (CompetitionFilter.SelectedItem as CompetitionReference)?.Id,
            ClubId = (ClubFilter.SelectedItem as ClubReference)?.Id,
            TeamName = TeamFilter.Text,
            From = FromFilter.Date?.Date is DateTime from ? new DateTimeOffset(from) : null,
            To = ToFilter.Date?.Date is DateTime to ? new DateTimeOffset(to.AddDays(1)) : null
        };

        if (SeasonFilter.SelectedItem is string season && season != AllLabel)
            criteria.Season = season;

        if (StatusFilter.SelectedIndex > 0)
            criteria.Status = Enum.GetValues<MatchStatus>()[StatusFilter.SelectedIndex - 1];

        return criteria;
    }

    private void Search()
    {
        var results = _matches.Search(ReadCriteria());
        MatchList.ItemsSource = results;
        ResultCountText.Text = results.Count switch
        {
            0 => "Aucun match",
            1 => "1 match",
            _ => $"{results.Count} matchs"
        };
        EmptyView.Visibility = results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        MatchList.Visibility = results.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnSearchClick(object sender, RoutedEventArgs e) => Search();

    private void OnResetClick(object sender, RoutedEventArgs e)
    {
        CompetitionFilter.SelectedItem = null;
        SeasonFilter.SelectedItem = null;
        ClubFilter.SelectedItem = null;
        StatusFilter.SelectedItem = null;
        TeamFilter.Text = string.Empty;
        FromFilter.Date = null;
        ToFilter.Date = null;
        Search();
    }

    private void OnMatchClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is MatchOverview overview)
            Frame.Navigate(typeof(MatchDetailPage), overview.Match.Id);
    }

    private async void OnImportClick(object sender, RoutedEventArgs e)
    {
        var report = await MatchImportDialog.ShowAsync(XamlRoot, App.MatchImportService);
        if (report is null)
            return;

        LoadFilters();
        Search();
    }

    private async void OnNewMatchClick(object sender, RoutedEventArgs e)
    {
        if (_competitions.Count == 0 || _clubs.Count < 2)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, new MatchValidationException(
                "Une compétition et au moins deux clubs doivent exister avant de créer un match " +
                "(gérés par les modules championnats et clubs)."));
            return;
        }

        var match = await MatchFormDialog.ShowAsync(XamlRoot, _competitions, _clubs);
        if (match is null)
            return;

        try
        {
            _matches.Create(match);
            LoadFilters();
            Frame.Navigate(typeof(MatchDetailPage), match.Id);
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
    }
}
