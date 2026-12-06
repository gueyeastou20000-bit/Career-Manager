using Carreer_manager.Components;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

/// <summary>
/// Historique des performances d'un joueur : match par match, évolution,
/// synthèse par saison et comparaison par 90 minutes. Les statistiques objectives
/// et les notes (subjectives) sont affichées séparément.
/// Paramètre de navigation facultatif : l'identifiant (Guid) du joueur à afficher.
/// </summary>
public sealed partial class PerformanceHistoryPage : Page
{
    private const string AllSeasons = "Toutes les saisons";
    private readonly IPerformanceHistoryService _history = App.PerformanceHistoryService;
    private Guid? _playerId;
    private bool _loading;

    public PerformanceHistoryPage()
    {
        InitializeComponent();
        foreach (var metric in Enum.GetValues<PerformanceMetric>())
            MetricPicker.Items.Add(new ComboBoxItem { Content = PerformanceMetricLabels.Label(metric), Tag = metric });
        MetricPicker.SelectedIndex = 0;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _playerId = e.Parameter as Guid?;
        LoadPlayers(null);
        if (_playerId is null) ShowEmpty();
    }

    private string? SelectedSeason =>
        SeasonPicker.SelectedItem is string s && s != AllSeasons ? s : null;

    private void LoadPlayers(string? search)
    {
        _loading = true;
        try
        {
            var players = _history.GetPlayers(search);
            PlayerPicker.Items.Clear();
            ComparePicker.Items.Clear();
            foreach (var player in players)
            {
                PlayerPicker.Items.Add(new ComboBoxItem { Content = PlayerLabel(player), Tag = player.Id });
                ComparePicker.Items.Add(new ListViewItem { Content = PlayerLabel(player), Tag = player.Id });
            }

            var selected = PlayerPicker.Items.OfType<ComboBoxItem>().FirstOrDefault(i => (Guid)i.Tag == _playerId);
            PlayerPicker.SelectedItem = selected;
            if (selected is not null) ComparePicker.SelectedItems.Add(
                ComparePicker.Items.OfType<ListViewItem>().First(i => (Guid)i.Tag == _playerId));
        }
        finally
        {
            _loading = false;
        }

        if (_playerId is Guid id && PlayerPicker.SelectedItem is not null) LoadPlayer(id);
    }

    private static string PlayerLabel(Player p) =>
        string.IsNullOrWhiteSpace(p.PrimaryPosition) ? p.FullName : $"{p.FullName} · {p.PrimaryPosition}";

    private void LoadPlayer(Guid playerId)
    {
        _loading = true;
        try
        {
            var previous = SelectedSeason;
            var seasons = new List<string> { AllSeasons };
            seasons.AddRange(_history.GetPlayerSeasons(playerId));
            SeasonPicker.ItemsSource = seasons;
            SeasonPicker.SelectedItem = previous is not null && seasons.Contains(previous) ? previous : AllSeasons;
        }
        finally
        {
            _loading = false;
        }
        Refresh();
    }

    private void Refresh()
    {
        if (_playerId is not Guid id) return;
        try
        {
            var history = _history.GetHistory(id, SelectedSeason);
            var t = history.Totals;
            var p90 = t.Per90;

            SummaryText.Text =
                $"{history.PlayerName} — {history.Season ?? "toutes saisons"} : {t.Matches} matchs, {t.Minutes} min, " +
                $"{t.Goals} buts, {t.Assists} passes décisives" +
                (history.AverageRating is double r ? $" · note moyenne {r:0.0} ({history.RatedMatches} matchs évalués)" : " · aucune évaluation");
            SummaryDetailText.Text =
                $"Par 90 min : {p90.Goals:0.00} buts · {p90.Assists:0.00} PD · {p90.Shots:0.00} tirs" +
                (p90.ExpectedGoals is double xg ? $" · {xg:0.00} xG" : string.Empty) +
                $" · {p90.Tackles + p90.Interceptions:0.00} tacles + interceptions" +
                (t.PassAccuracyPct is double pct ? $" · passes {pct:0.0} %" : string.Empty) +
                (p90.IsReliable ? string.Empty : $"  (moins de {Per90Stats.ReliableMinutesThreshold} min : valeurs /90 indicatives)");

            EntryList.ItemsSource = history.Entries.Reverse().ToList();
            DrawChart();
            DrawSeasons(id);
        }
        catch (Exception ex)
        {
            _ = MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
    }

    private void ShowEmpty()
    {
        SummaryText.Text = "Choisissez un joueur pour afficher son historique.";
        SummaryDetailText.Text = string.Empty;
        EntryList.ItemsSource = null;
        EvolutionChart.Render(null);
        SeasonPanel.Children.Clear();
    }

    private void DrawChart()
    {
        if (_playerId is not Guid id || MetricPicker.SelectedItem is not ComboBoxItem { Tag: PerformanceMetric metric }) return;
        EvolutionChart.Render(_history.GetSeries(id, metric, SelectedSeason));
    }

    private void DrawSeasons(Guid playerId)
    {
        SeasonPanel.Children.Clear();
        var summaries = _history.GetSeasonSummaries(playerId);
        if (summaries.Count == 0)
        {
            SeasonPanel.Children.Add(new TextBlock { Text = "Aucune saison enregistrée.", Style = Style("CM.MutedText") });
            return;
        }

        foreach (var s in summaries)
        {
            var t = s.Totals;
            var p90 = t.Per90;
            var card = new StackPanel { Spacing = 4 };
            card.Children.Add(new TextBlock { Text = $"Saison {s.Season} · {s.CompetitionsLabel}", Style = Style("CM.SectionTitle") });
            card.Children.Add(new TextBlock
            {
                Text = $"Statistiques : {t.Matches} matchs ({t.Starts} titularisations) · {t.Minutes} min · {t.Goals} buts · " +
                       $"{t.Assists} PD · {t.Shots} tirs ({t.ShotsOnTarget} cadrés)" +
                       (t.ExpectedGoals is double xg ? $" · xG {xg:0.00}" : string.Empty) +
                       (t.PassAccuracyPct is double pct ? $" · passes {pct:0.0} %" : string.Empty) +
                       (t.DuelSuccessPct is double duels ? $" · duels {duels:0.0} %" : string.Empty),
                Style = Style("CM.BodyText"),
                TextWrapping = TextWrapping.WrapWholeWords
            });
            card.Children.Add(new TextBlock
            {
                Text = $"Par 90 min : {p90.Goals:0.00} buts · {p90.Assists:0.00} PD · {p90.Shots:0.00} tirs" +
                       (p90.ExpectedGoals is double xg90 ? $" · {xg90:0.00} xG" : string.Empty) +
                       (p90.DistanceKm is double km ? $" · {km:0.0} km" : string.Empty),
                Style = Style("CM.MutedText"),
                TextWrapping = TextWrapping.WrapWholeWords
            });
            card.Children.Add(new TextBlock
            {
                Text = s.AverageRating is double r
                    ? $"Évaluations : note moyenne {r:0.0} sur {s.RatedMatches} matchs évalués"
                    : "Évaluations : aucune",
                Style = Style("CM.MutedText")
            });
            SeasonPanel.Children.Add(new Border { Style = Style("CM.Card"), Padding = new Thickness(16, 12, 16, 12), Child = card });
        }
    }

    private void DrawComparison(IReadOnlyList<PlayerComparisonRow> rows)
    {
        ComparePanel.Children.Clear();
        if (rows.Count == 0)
        {
            ComparePanel.Children.Add(new TextBlock { Text = "Sélectionnez au moins un joueur.", Style = Style("CM.MutedText") });
            return;
        }

        var headers = new[] { "Joueur", "Poste", "Matchs", "Min", "Buts/90", "PD/90", "Tirs/90", "xG/90", "Passes %", "Tac.+Int./90", "Duels %", "Note moy." };
        var grid = new Grid { ColumnSpacing = 14, RowSpacing = 8 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(180) });
        for (int c = 1; c < headers.Length; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        for (int r = 0; r <= rows.Count; r++)
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        for (int c = 0; c < headers.Length; c++)
            Cell(grid, 0, c, headers[c], "CM.MutedText");

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var t = row.Totals;
            var p = row.Per90;
            var values = new[]
            {
                row.PlayerName, row.Position, t.Matches.ToString(), t.Minutes.ToString(),
                p.Goals.ToString("0.00"), p.Assists.ToString("0.00"), p.Shots.ToString("0.00"),
                p.ExpectedGoals?.ToString("0.00") ?? "—",
                t.PassAccuracyPct?.ToString("0.0") ?? "—",
                (p.Tackles + p.Interceptions).ToString("0.00"),
                t.DuelSuccessPct?.ToString("0.0") ?? "—",
                row.RatingLabel
            };
            for (int c = 0; c < values.Length; c++)
            {
                var cell = Cell(grid, i + 1, c, values[c], c == 0 ? "CM.SectionTitle" : "CM.BodyText");
                if (c == 3 && !p.IsReliable) ToolTipService.SetToolTip(cell, row.ReliabilityLabel);
            }
        }

        ComparePanel.Children.Add(new Border { Style = Style("CM.Card"), Padding = new Thickness(16), Child = grid });
        ComparePanel.Children.Add(new TextBlock
        {
            Text = $"Valeurs ramenées à 90 minutes ; sous {Per90Stats.ReliableMinutesThreshold} minutes elles sont peu représentatives. " +
                   "La note moyenne est issue des évaluations (subjectif), les autres colonnes des statistiques (objectif).",
            Style = Style("CM.MutedText"),
            TextWrapping = TextWrapping.WrapWholeWords
        });
    }

    private static TextBlock Cell(Grid grid, int row, int column, string text, string style)
    {
        var block = new TextBlock { Text = text, Style = Style(style), TextTrimming = TextTrimming.CharacterEllipsis };
        Grid.SetRow(block, row);
        Grid.SetColumn(block, column);
        grid.Children.Add(block);
        return block;
    }

    private static Style Style(string key) => (Style)Application.Current.Resources[key];

    private void OnPlayerSearchChanged(object sender, TextChangedEventArgs e) => LoadPlayers(PlayerSearchBox.Text);

    private void OnPlayerChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PlayerPicker.SelectedItem is not ComboBoxItem { Tag: Guid id }) return;
        _playerId = id;
        LoadPlayer(id);
    }

    private void OnSeasonChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) Refresh();
    }

    private void OnMetricChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading) DrawChart();
    }

    private void OnCompareClick(object sender, RoutedEventArgs e)
    {
        var ids = ComparePicker.SelectedItems.OfType<ListViewItem>().Select(i => (Guid)i.Tag).ToList();
        try
        {
            DrawComparison(_history.Compare(ids, SelectedSeason));
        }
        catch (Exception ex)
        {
            _ = MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
    }

    private async void OnRefreshSeasonStatsClick(object sender, RoutedEventArgs e)
    {
        if (_playerId is not Guid id)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, new MatchValidationException("Choisissez d'abord un joueur."));
            return;
        }

        try
        {
            var rows = _history.RefreshSeasonStats(id);
            var text = rows.Count == 0
                ? "Aucun match terminé : aucune statistique de saison à enregistrer."
                : string.Join("\n", rows.Select(r => $"{r.Season} · {r.Competition} : {r.MatchesPlayed} matchs, {r.MinutesPlayed} min, {r.Goals} buts, {r.Assists} PD"));
            var dialog = MatchUi.Dialog(XamlRoot, "Statistiques de saison mises à jour",
                new TextBlock { Text = text, TextWrapping = TextWrapping.WrapWholeWords }, primary: string.Empty);
            dialog.CloseButtonText = "Fermer";
            await dialog.ShowAsync();
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
    }
}
