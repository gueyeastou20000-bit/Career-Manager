using System.Globalization;
using Carreer_manager.Services.Analysis;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed record SeasonRowView(string Season, int Matches, int Goals, string Average, string Cards, string Champion, string TopScorer) { public override string ToString() => $"{Season}, champion {Champion}"; }
public sealed record StandingView(StandingRow Row, int Rank, string Team, int Played, int Won, int Drawn, int Lost, string GoalsText, int Points) { public override string ToString() => $"{Rank}. {Team}, {Points} pts"; }

public sealed partial class CompetitionAnalysisPage : Page
{
    private const string AllSeasons = "Toutes les saisons";
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private bool _loading;

    public CompetitionAnalysisPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            var competitions = App.CompetitionAnalysis.GetCompetitions();
            _loading = true;
            CompetitionPicker.ItemsSource = competitions;
            _loading = false;
            if (competitions.Count == 0)
            {
                Show(InfoBarSeverity.Informational, "Aucune compétition avec des matchs enregistrés.");
                return;
            }
            CompetitionPicker.SelectedIndex = 0;
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private void OnCompetitionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || CompetitionPicker.SelectedItem is not CompetitionOption competition) return;
        var seasons = App.CompetitionAnalysis.GetSeasons(competition.Id);
        _loading = true;
        SeasonPicker.ItemsSource = new[] { AllSeasons }.Concat(seasons).ToArray();
        _loading = false;
        // Par défaut : la saison la plus récente déjà bien fournie (au moins 10 matchs terminés).
        int preferred = -1;
        for (int i = 0; i < seasons.Count; i++)
        {
            if (App.CompetitionAnalysis.Analyze(competition.Id, seasons[i]).Overview.Matches >= 10) { preferred = i; break; }
        }
        SeasonPicker.SelectedIndex = preferred >= 0 ? preferred + 1 : (seasons.Count > 0 ? 1 : 0);
    }

    private void OnSeasonChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) Render();
    }

    private void Render()
    {
        if (CompetitionPicker.SelectedItem is not CompetitionOption competition || SeasonPicker.SelectedItem is not string choice) return;
        try
        {
            string? season = choice == AllSeasons ? null : choice;
            var analysis = App.CompetitionAnalysis.Analyze(competition.Id, season);
            var o = analysis.Overview;
            KpiMatches.Text = o.Matches.ToString(Fr);
            KpiGoals.Text = o.Goals.ToString(Fr);
            KpiAverage.Text = o.GoalsPerMatch.ToString("0.00", Fr);
            KpiYellow.Text = o.YellowCards.ToString(Fr);
            KpiRed.Text = o.RedCards.ToString(Fr);
            KpiResults.Text = $"{o.HomeWins} / {o.Draws} / {o.AwayWins}";

            SeasonsCard.Visibility = season is null ? Visibility.Visible : Visibility.Collapsed;
            SeasonsList.ItemsSource = analysis.Seasons.Select(s => new SeasonRowView(s.Season, s.Matches, s.Goals,
                s.GoalsPerMatch.ToString("0.00", Fr), $"{s.YellowCards} / {s.RedCards}", s.Champion, s.TopScorer)).ToArray();

            StandingsCard.Visibility = season is null ? Visibility.Collapsed : Visibility.Visible;
            StandingsTitle.Text = $"CLASSEMENT {season}";
            StandingsList.ItemsSource = analysis.Standings.Select(r => new StandingView(r, r.Rank, r.Team, r.Played, r.Won, r.Drawn, r.Lost,
                $"{r.GoalsFor}:{r.GoalsAgainst}", r.Points)).ToArray();

            Fill(ScorersList, ScorersEmpty, analysis.TopScorers);
            Fill(AssistsList, AssistsEmpty, analysis.TopAssists);
            Fill(RatingsList, RatingsEmpty, analysis.BestRatings);
            Fill(KeepersList, KeepersEmpty, analysis.Goalkeepers);
            Fill(YellowsList, YellowsEmpty, analysis.YellowCards);
            Fill(RedsList, RedsEmpty, analysis.RedCards);

            MessageBar.IsOpen = false;
            if (o.Matches == 0) Show(InfoBarSeverity.Informational, "Aucun match terminé pour cette sélection.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private static void Fill(ItemsControl list, TextBlock empty, IReadOnlyList<LeaderRow> rows)
    {
        list.ItemsSource = rows;
        empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Show(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }
}
