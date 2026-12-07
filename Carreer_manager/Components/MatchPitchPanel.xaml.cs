using Carreer_manager.Enums;
using Carreer_manager.Services;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace Carreer_manager.Components;

/// <summary>
/// Onglet « Terrain » : formations, actions et événements positionnés, comparaison des équipes.
/// </summary>
public sealed partial class MatchPitchPanel : UserControl
{
    private readonly IMatchAnalysisService _analysis = App.MatchAnalysisService;
    private readonly IMatchStatisticsService _statistics = App.MatchStatisticsService;
    private MatchOverview? _overview;
    private MatchPitchData? _data;

    public MatchPitchPanel()
    {
        InitializeComponent();
        Pitch.PitchClicked += OnPitchClicked;
    }

    public void Load(MatchOverview overview)
    {
        _overview = overview;
        SideFilter.ItemsSource = new[] { "Les deux équipes", overview.HomeName, overview.AwayName };
        SideFilter.SelectedIndex = 0;
        DirectionText.Text = $"→ {overview.HomeName} attaque vers la droite · ← {overview.AwayName} vers la gauche";
        Refresh();
    }

    private void Refresh()
    {
        if (_overview is null) return;
        _data = _analysis.GetPitchData(_overview.Match.Id);
        if (_data is null) return;

        AddActionButton.IsEnabled = _overview.Match.Status is MatchStatus.Live or MatchStatus.Finished;
        ComparisonList.ItemsSource = _data.TeamStatistics.HasData ? _data.TeamStatistics.Rows : Array.Empty<TeamStatComparison>();
        NoStatsText.Visibility = _data.TeamStatistics.HasData ? Visibility.Collapsed : Visibility.Visible;
        Redraw();
    }

    private void Redraw()
    {
        if (_data is null) return;
        var layers = PitchLayers.None;
        if (FormationsLayer.IsChecked == true) layers |= PitchLayers.Formations;
        if (ShotsLayer.IsChecked == true) layers |= PitchLayers.Shots;
        if (KeyPassesLayer.IsChecked == true) layers |= PitchLayers.KeyPasses;
        if (OtherLayer.IsChecked == true) layers |= PitchLayers.OtherActions;
        if (EventsLayer.IsChecked == true) layers |= PitchLayers.MatchEvents;

        TeamSide? side = SideFilter.SelectedIndex switch { 1 => TeamSide.Home, 2 => TeamSide.Away, _ => null };
        Pitch.Render(_data, layers, side);
        ActionsList.ItemsSource = _data.Actions.Where(a => side is null || a.Side == side).ToList();
    }

    private void OnLayerChanged(object sender, RoutedEventArgs e) => Redraw();

    private void OnSideChanged(object sender, SelectionChangedEventArgs e) => Redraw();

    private async void OnAddActionClick(object sender, RoutedEventArgs e) => await AddActionAsync(null);

    private async void OnPitchClicked(object? sender, Point point)
    {
        // Le point n'est convertible que si l'équipe est connue.
        if (!AddActionButton.IsEnabled || SideFilter.SelectedIndex == 0) return;
        await AddActionAsync(point);
    }

    /// <summary>Le point cliqué (repère affiché) est converti dans le repère de l'équipe choisie.</summary>
    private async Task AddActionAsync(Point? displayPoint)
    {
        if (_overview is null) return;
        var participants = _statistics.GetPlayerStatistics(_overview.Match.Id).Where(l => l.Performance.MinutesPlayed > 0).ToList();
        if (participants.Count == 0)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, new MatchValidationException(
                "Aucun joueur avec du temps de jeu : saisissez d'abord les statistiques individuelles."));
            return;
        }

        TeamSide side = SideFilter.SelectedIndex == 2 ? TeamSide.Away : TeamSide.Home;
        (double, double)? start = displayPoint is { } p ? MatchAnalysisService.ToDisplay(side, p.X, p.Y) : null;
        var candidates = SideFilter.SelectedIndex == 0 ? participants : participants.Where(l => l.Side == side).ToList();

        var action = await PitchActionDialog.ShowAsync(XamlRoot, candidates, start);
        if (action is null) return;

        try
        {
            _analysis.RecordAction(action);
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
        Refresh();
    }

    private async void OnDeleteActionClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not Guid id) return;
        if (!await UiDialogs.ConfirmAsync(XamlRoot, "Supprimer cette action ?", "Cette action est définitive.", "Supprimer", destructive: true))
            return;
        try
        {
            _analysis.DeleteAction(id);
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
        Refresh();
    }
}
