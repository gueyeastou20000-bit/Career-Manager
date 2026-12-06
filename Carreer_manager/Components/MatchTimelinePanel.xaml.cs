using Carreer_manager.Enums;
using Carreer_manager.Services;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Carreer_manager.Components;

/// <summary>
/// Onglet « Chronologie » de la fiche match : fil des événements et saisie.
/// </summary>
public sealed partial class MatchTimelinePanel : UserControl
{
    private readonly IMatchEventService _events = App.MatchEventService;
    private MatchOverview? _overview;
    private IReadOnlyList<MatchTimelineEntry> _entries = Array.Empty<MatchTimelineEntry>();

    public MatchTimelinePanel()
    {
        InitializeComponent();
    }

    public static Brush EventBrush(MatchEventType type) => type switch
    {
        MatchEventType.Goal or MatchEventType.PenaltyGoal => MatchUi.Brush("CM.SuccessBrush"),
        MatchEventType.OwnGoal or MatchEventType.RedCard or MatchEventType.SecondYellowCard or MatchEventType.Injury => MatchUi.Brush("CM.DangerBrush"),
        MatchEventType.YellowCard or MatchEventType.PenaltyMissed => MatchUi.Brush("CM.WarningBrush"),
        MatchEventType.Substitution or MatchEventType.BigChance => MatchUi.Brush("CM.InfoBrush"),
        _ => MatchUi.Brush("CM.TextSecondaryBrush")
    };

    public void Load(MatchOverview overview)
    {
        _overview = overview;
        Refresh();
    }

    private void Refresh()
    {
        if (_overview is null) return;
        Guid matchId = _overview.Match.Id;

        _entries = _events.GetTimeline(matchId);
        TimelineList.ItemsSource = _entries;
        EmptyView.Visibility = _entries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        bool editable = _overview.Match.Status is MatchStatus.Live or MatchStatus.Finished;
        AddButton.IsEnabled = editable;

        var (home, away) = _events.GetScoreFromEvents(matchId);
        EventsScoreText.Text = $"{_entries.Count} événement(s) · buts enregistrés : {home} - {away}";

        var warnings = _events.GetConsistencyWarnings(matchId);
        WarningBar.Message = string.Join(" ", warnings);
        WarningBar.IsOpen = warnings.Count > 0;
    }

    private async void OnAddClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null) return;
        var created = await MatchEventDialog.ShowAsync(XamlRoot, _events, _overview);
        if (created is null) return;
        await RunAsync(() => _events.Record(created));
    }

    private async void OnEditClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null || (sender as FrameworkElement)?.Tag is not Guid id) return;
        var entry = _entries.FirstOrDefault(x => x.Event.Id == id);
        if (entry is null) return;

        var edited = await MatchEventDialog.ShowAsync(XamlRoot, _events, _overview, entry.Event);
        if (edited is null) return;
        await RunAsync(() => _events.Update(edited));
    }

    private async void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not Guid id) return;
        if (!await UiDialogs.ConfirmAsync(XamlRoot, "Supprimer cet événement ?", "Cette action est définitive.", "Supprimer", destructive: true))
            return;
        await RunAsync(() => _events.Delete(id));
    }

    private async Task RunAsync(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, ex);
        }
        Refresh();
    }
}
