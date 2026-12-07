using Carreer_manager.Enums;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Components;

/// <summary>
/// Onglet « Notes » de la fiche match : évaluations subjectives, synthèse et historique.
/// </summary>
public sealed partial class MatchRatingsPanel : UserControl
{
    private readonly IPlayerRatingService _ratings = App.PlayerRatingService;
    private readonly IMatchStatisticsService _statistics = App.MatchStatisticsService;
    private MatchOverview? _overview;
    private IReadOnlyList<PlayerRatingView> _views = Array.Empty<PlayerRatingView>();

    public MatchRatingsPanel()
    {
        InitializeComponent();
    }

    public static double RowOpacity(bool isCurrent) => isCurrent ? 1.0 : 0.55;

    public void Load(MatchOverview overview)
    {
        _overview = overview;
        Refresh();
    }

    private void Refresh()
    {
        if (_overview is null) return;
        Guid matchId = _overview.Match.Id;

        var evaluator = _ratings.CurrentEvaluator;
        bool finished = _overview.Match.Status == MatchStatus.Finished;
        bool roleAllowed = evaluator is not null && PlayerRatingService.EvaluatorRoles.Contains(evaluator.Role);
        RateButton.IsEnabled = finished && roleAllowed;

        (EvaluatorBar.Severity, EvaluatorBar.Message) = (evaluator, finished) switch
        {
            (null, _) => (InfoBarSeverity.Warning,
                "Aucun utilisateur authentifié : les évaluations sont consultables mais ne peuvent pas être créées " +
                "tant que le module d'authentification n'est pas relié (IMatchEvaluatorProvider)."),
            (_, false) => (InfoBarSeverity.Informational, "Les joueurs peuvent être évalués une fois le match terminé."),
            _ when !roleAllowed => (InfoBarSeverity.Warning, $"Le rôle « {MatchLabels.Role(evaluator!.Role)} » ne peut pas évaluer de joueur."),
            _ => (InfoBarSeverity.Informational, $"Évaluateur : {evaluator!.DisplayName} ({MatchLabels.Role(evaluator.Role)}).")
        };
        EvaluatorBar.IsOpen = true;

        var summary = _ratings.GetMatchSummary(matchId);
        SummaryList.ItemsSource = summary;
        NoSummaryText.Visibility = summary.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        _views = _ratings.GetMatchRatings(matchId).OrderByDescending(v => v.Rating.EvaluatedAt).ToList();
        RatingsList.ItemsSource = _views;
    }

    private async void OnRateClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null) return;
        var participants = _statistics.GetPlayerStatistics(_overview.Match.Id);
        if (participants.Count == 0)
        {
            await MatchUi.ShowErrorAsync(XamlRoot, new MatchValidationException(
                "Aucun joueur dans les statistiques du match : saisissez d'abord les participants (onglet Statistiques)."));
            return;
        }

        var draft = await RatingDialog.ShowAsync(XamlRoot, _ratings, participants, _overview.Match.Id);
        if (draft is null) return;
        await RunAsync(() => _ratings.Rate(draft));
    }

    private async void OnReviseClick(object sender, RoutedEventArgs e)
    {
        if (_overview is null || (sender as FrameworkElement)?.Tag is not Guid id) return;
        var view = _views.FirstOrDefault(v => v.Rating.Id == id);
        if (view is null) return;

        var draft = await RatingDialog.ShowAsync(XamlRoot, _ratings, _statistics.GetPlayerStatistics(_overview.Match.Id), _overview.Match.Id, view.Rating);
        if (draft is null) return;
        await RunAsync(() => _ratings.Revise(id, draft));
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
