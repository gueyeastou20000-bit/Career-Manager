using Carreer_manager.Enums;
using Carreer_manager.Services;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Components;

/// <summary>
/// Onglet « Statistiques » de la fiche match : comparaison collective et tableau individuel.
/// Uniquement des données objectives ; les notes subjectives ont leur propre onglet.
/// </summary>
public sealed partial class MatchStatisticsPanel : UserControl
{
    private readonly IMatchStatisticsService _statistics = App.MatchStatisticsService;
    private MatchOverview? _overview;
    private IReadOnlyList<PlayerMatchStatLine> _lines = Array.Empty<PlayerMatchStatLine>();

    public MatchStatisticsPanel()
    {
        InitializeComponent();
    }

    /// <summary>Déclenché après une modification (pour rafraîchir les autres onglets).</summary>
    public event EventHandler? DataChanged;

    public void Load(MatchOverview overview)
    {
        _overview = overview;
        Refresh();
    }

    private void Refresh()
    {
        if (_overview is null) return;
        Guid matchId = _overview.Match.Id;
        bool editable = _overview.Match.Status is MatchStatus.Live or MatchStatus.Finished;
        EditTeamButton.IsEnabled = editable;
        AddPlayerButton.IsEnabled = editable;

        HomeHeader.Text = _overview.HomeName;
        AwayHeader.Text = _overview.AwayName;
        var team = _statistics.GetTeamStatistics(matchId);
        TeamStatsList.ItemsSource = team.HasData ? team.Rows : Array.Empty<TeamStatComparison>();
        NoTeamStatsText.Visibility = team.HasData ? Visibility.Collapsed : Visibility.Visible;

        _lines = _statistics.GetPlayerStatistics(matchId);
        RefreshPlayers();

        var warnings = _statistics.GetConsistencyWarnings(matchId);
        WarningBar.Message = string.Join(" ", warnings);
        WarningBar.IsOpen = warnings.Count > 0;
    }

    private void RefreshPlayers()
    {
        if (_overview is null) return;
        bool per90 = Per90Toggle.IsOn;
        var home = _lines.Where(l => l.Side == TeamSide.Home).Select(l => new PlayerStatRow(l, per90)).ToList();
        var away = _lines.Where(l => l.Side == TeamSide.Away).Select(l => new PlayerStatRow(l, per90)).ToList();
        HomePlayersTitle.Text = $"{_overview.HomeName} ({home.Count})";
        AwayPlayersTitle.Text = $"{_overview.AwayName} ({away.Count})";
        HomePlayersList.ItemsSource = home;
        AwayPlayersList.ItemsSource = away;
        Per90Note.Visibility = per90 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnPer90Toggled(object sender, RoutedEventArgs e) => RefreshPlayers();

    private async void OnEditTeamClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null) return;
        var result = await TeamStatsDialog.ShowAsync(XamlRoot, _overview, _statistics.GetTeamStatistics(_overview.Match.Id));
        if (result is null) return;
        await RunAsync(() => _statistics.SaveTeamStatistics(_overview.Match.Id, result.Home, result.Away));
    }

    private async void OnAddPlayerClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null) return;
        var performance = await PlayerPerformanceDialog.ShowAsync(XamlRoot, App.MatchEventService, _overview);
        if (performance is null) return;
        await RunAsync(() => _statistics.SavePlayerPerformance(performance));
    }

    private async void OnEditPlayerClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null || (sender as FrameworkElement)?.Tag is not Guid id) return;
        var line = _lines.FirstOrDefault(l => l.Performance.Id == id);
        if (line is null) return;
        var performance = await PlayerPerformanceDialog.ShowAsync(XamlRoot, App.MatchEventService, _overview, line.Performance);
        if (performance is null) return;
        await RunAsync(() => _statistics.SavePlayerPerformance(performance));
    }

    private async void OnDeletePlayerClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not Guid id) return;
        if (!await UiDialogs.ConfirmAsync(XamlRoot, "Supprimer ces statistiques ?",
                "La performance du joueur et ses actions sur le terrain seront supprimées.", "Supprimer", destructive: true))
            return;
        await RunAsync(() => _statistics.DeletePlayerPerformance(id));
    }

    private async Task RunAsync(Action action)
    {
        try
        {
            action();
            DataChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
        Refresh();
    }
}
