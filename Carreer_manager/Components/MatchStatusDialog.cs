using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Carreer_manager.Components.MatchUi;

namespace Carreer_manager.Components;

/// <summary>
/// Changement d'état d'un match : seules les transitions autorisées sont proposées.
/// </summary>
public static class MatchStatusDialog
{
    public sealed record Result(MatchStatus Status, int? HomeScore, int? AwayScore);

    public static async Task<Result?> ShowAsync(XamlRoot root, Match match, string homeName, string awayName)
    {
        var options = MatchRules.GetNextStatuses(match.Status).ToList();
        if (match.Status is MatchStatus.Live or MatchStatus.Finished)
            options.Insert(0, match.Status); // correction du score sans changer d'état

        if (options.Count == 0)
        {
            await ShowErrorAsync(root, new MatchValidationException(
                $"Un match « {MatchLabels.Status(match.Status)} » ne peut plus changer d'état."));
            return null;
        }

        var status = new ComboBox { ItemsSource = options.Select(MatchLabels.Status).ToList(), SelectedIndex = 0 };
        var homeScore = IntBox(match.HomeScore ?? 0, 0, 99);
        var awayScore = IntBox(match.AwayScore ?? 0, 0, 99);
        var scores = TwoColumns(Field(homeName, homeScore), Field(awayName, awayScore));

        void Refresh() =>
            scores.Visibility = options[Math.Max(0, status.SelectedIndex)] is MatchStatus.Live or MatchStatus.Finished
                ? Visibility.Visible : Visibility.Collapsed;
        status.SelectionChanged += (_, _) => Refresh();
        Refresh();

        var content = new StackPanel { Spacing = 12, MinWidth = 380 };
        content.Children.Add(Field("Nouvel état", status));
        content.Children.Add(scores);

        var dialog = Dialog(root, "État du match", content, "Appliquer");
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
            return null;

        var chosen = options[Math.Max(0, status.SelectedIndex)];
        bool withScore = chosen is MatchStatus.Live or MatchStatus.Finished;
        return new Result(chosen, withScore ? ReadInt(homeScore) ?? 0 : null, withScore ? ReadInt(awayScore) ?? 0 : null);
    }
}
