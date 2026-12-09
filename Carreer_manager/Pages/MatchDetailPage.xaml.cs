using Carreer_manager.Components;
using Carreer_manager.Services;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

/// <summary>
/// Fiche détaillée d'un match : en-tête (équipes, logos, score, état, date, stade,
/// compétition), informations générales et onglets d'analyse.
/// Paramètre de navigation : l'identifiant (Guid) du match.
/// </summary>
public sealed partial class MatchDetailPage : Page
{
    private readonly IMatchService _matches = App.MatchService;
    private MatchOverview? _overview;

    public MatchDetailPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is Guid matchId)
            Load(matchId);
    }

    private void OnAiAnalysisClick(object sender, RoutedEventArgs e)
    {
        if (_overview is not null)
            Frame.Navigate(typeof(AiStudioPage), new AiStudioRequest("Match", MatchId: _overview.Match.Id));
    }

    private void Load(Guid matchId)
    {
        _overview = _matches.GetOverview(matchId);
        if (_overview is null)
        {
            HomeNameText.Text = "Match introuvable";
            AnalysisPivot.Visibility = Visibility.Collapsed;
            return;
        }

        var match = _overview.Match;
        HomeNameText.Text = _overview.HomeName;
        AwayNameText.Text = _overview.AwayName;
        HomeFormationText.Text = match.HomeFormation;
        AwayFormationText.Text = match.AwayFormation;
        HomeLogoHost.Content = MatchUi.CreateLogo(_overview.HomeLogoPath, _overview.HomeName, 64);
        AwayLogoHost.Content = MatchUi.CreateLogo(_overview.AwayLogoPath, _overview.AwayName, 64);
        CompetitionText.Text = string.IsNullOrEmpty(match.Round)
            ? $"{_overview.CompetitionName} · {match.Season}"
            : $"{_overview.CompetitionName} · {match.Season} · {match.Round}";
        ScoreText.Text = _overview.ScoreLabel;
        StatusText.Text = _overview.StatusLabel;
        StatusText.Foreground = MatchUi.StatusBrush(match.Status);
        StatusBadge.BorderBrush = MatchUi.StatusBrush(match.Status);
        DateText.Text = _overview.DateLabel;
        StadiumText.Text = match.Stadium;

        FillInformation();
        LoadAnalysisTabs(_overview);
    }

    /// <summary>Point d'entrée des onglets ajoutés par les autres fonctionnalités du module.</summary>
    private void LoadAnalysisTabs(MatchOverview overview)
    {
        TimelinePanel.Load(overview);
        StatisticsPanel.Load(overview);
        PitchPanel.Load(overview);
        RatingsPanel.Load(overview);
    }

    private void FillInformation()
    {
        var match = _overview!.Match;
        InfoGrid.Children.Clear();
        InfoGrid.RowDefinitions.Clear();

        var rows = new (string Label, string Value)[]
        {
            ("Compétition", _overview.CompetitionName),
            ("Saison", match.Season),
            ("Journée / phase", Fallback(match.Round)),
            ("Domicile", _overview.HomeName),
            ("Extérieur", _overview.AwayName),
            ("Coup d'envoi", _overview.DateLabel),
            ("Stade", Fallback(match.Stadium)),
            ("État", _overview.StatusLabel),
            ("Score", _overview.ScoreLabel),
            ("Formations", $"{Fallback(match.HomeFormation)} / {Fallback(match.AwayFormation)}"),
            ("Notes", Fallback(match.Notes)),
            ("Dernière mise à jour", match.UpdatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm"))
        };

        for (int i = 0; i < rows.Length; i++)
        {
            InfoGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock { Text = rows[i].Label, Style = (Style)Application.Current.Resources["CM.MutedText"] };
            var value = new TextBlock { Text = rows[i].Value, Style = (Style)Application.Current.Resources["CM.BodyText"], TextWrapping = TextWrapping.Wrap };
            Grid.SetRow(label, i);
            Grid.SetRow(value, i);
            Grid.SetColumn(value, 1);
            InfoGrid.Children.Add(label);
            InfoGrid.Children.Add(value);
        }
    }

    private static string Fallback(string value) => string.IsNullOrWhiteSpace(value) ? "—" : value;

    private void OnBackClick(object sender, RoutedEventArgs e)
    {
        if (Frame.CanGoBack)
            Frame.GoBack();
        else
            Frame.Navigate(typeof(MatchesPage));
    }

    private async void OnStatusClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null) return;
        var result = await MatchStatusDialog.ShowAsync(XamlRoot, _overview.Match, _overview.HomeName, _overview.AwayName);
        if (result is null) return;

        try
        {
            _matches.ChangeStatus(_overview.Match.Id, result.Status, result.HomeScore, result.AwayScore);
            Load(_overview.Match.Id);
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
    }

    private async void OnEditClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null) return;
        var edited = await MatchFormDialog.ShowAsync(XamlRoot, _matches.GetCompetitions(), _matches.GetClubs(), _overview.Match);
        if (edited is null) return;

        try
        {
            _matches.Update(edited);
            Load(edited.Id);
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null) return;
        bool confirmed = await UiDialogs.ConfirmAsync(
            XamlRoot,
            "Supprimer ce match ?",
            "Les événements, statistiques et performances du match seront supprimés. " +
            "Un match possédant des évaluations ne peut pas être supprimé.",
            "Supprimer",
            destructive: true);
        if (!confirmed) return;

        try
        {
            _matches.Delete(_overview.Match.Id);
            OnBackClick(sender, e);
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
    }
}
