using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Carreer_manager.Components.MatchUi;

namespace Carreer_manager.Components;

/// <summary>
/// Saisie des statistiques collectives des deux équipes. Champ vide = donnée non disponible.
/// </summary>
public static class TeamStatsDialog
{
    public sealed record Result(MatchTeamStats Home, MatchTeamStats Away);

    public static async Task<Result?> ShowAsync(XamlRoot root, MatchOverview overview, MatchTeamStatistics current)
    {
        var home = current.Home ?? new MatchTeamStats { Side = TeamSide.Home };
        var away = current.Away ?? new MatchTeamStats { Side = TeamSide.Away };

        var rows = new (string Label, NumberBox Home, NumberBox Away)[]
        {
            ("Possession (%)", DecimalBox(home.PossessionPct, 0, 100, 0.5), DecimalBox(away.PossessionPct, 0, 100, 0.5)),
            ("Tirs", IntBox(home.Shots, 0, 99), IntBox(away.Shots, 0, 99)),
            ("Tirs cadrés", IntBox(home.ShotsOnTarget, 0, 99), IntBox(away.ShotsOnTarget, 0, 99)),
            ("Corners", IntBox(home.Corners, 0, 99), IntBox(away.Corners, 0, 99)),
            ("Fautes", IntBox(home.Fouls, 0, 99), IntBox(away.Fouls, 0, 99)),
            ("Passes réussies", IntBox(home.PassesCompleted, 0, 2000), IntBox(away.PassesCompleted, 0, 2000)),
            ("Passes tentées", IntBox(home.PassesAttempted, 0, 2000), IntBox(away.PassesAttempted, 0, 2000)),
            ("Duels remportés", IntBox(home.DuelsWon, 0, 500), IntBox(away.DuelsWon, 0, 500))
        };

        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 8, MinWidth = 480 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddCell(grid, new TextBlock { Text = overview.HomeName, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, 0, 1);
        AddCell(grid, new TextBlock { Text = overview.AwayName, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }, 0, 2);

        for (int i = 0; i < rows.Length; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            AddCell(grid, new TextBlock { Text = rows[i].Label, VerticalAlignment = VerticalAlignment.Center }, i + 1, 0);
            AddCell(grid, rows[i].Home, i + 1, 1);
            AddCell(grid, rows[i].Away, i + 1, 2);
        }

        var errors = ErrorText();
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(new TextBlock { Text = "Laissez un champ vide si la donnée n'est pas disponible.", Style = (Style)Application.Current.Resources["CM.MutedText"] });
        content.Children.Add(grid);
        content.Children.Add(errors);

        MatchTeamStats Read(MatchTeamStats target, Func<(string, NumberBox, NumberBox), NumberBox> pick)
        {
            target.PossessionPct = ReadDouble(pick(rows[0]));
            target.Shots = ReadInt(pick(rows[1]));
            target.ShotsOnTarget = ReadInt(pick(rows[2]));
            target.Corners = ReadInt(pick(rows[3]));
            target.Fouls = ReadInt(pick(rows[4]));
            target.PassesCompleted = ReadInt(pick(rows[5]));
            target.PassesAttempted = ReadInt(pick(rows[6]));
            target.DuelsWon = ReadInt(pick(rows[7]));
            return target;
        }

        var dialog = Dialog(root, "Statistiques collectives", content);
        dialog.PrimaryButtonClick += (_, args) =>
        {
            Read(home, r => r.Item2);
            Read(away, r => r.Item3);
            var problems = PerformanceRules.Validate(home, away).Concat(PerformanceRules.Validate(away, null)).Distinct().ToList();
            if (problems.Count > 0)
            {
                ShowErrors(errors, problems);
                args.Cancel = true;
            }
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? new Result(home, away) : null;
    }

    private static void AddCell(Grid grid, FrameworkElement element, int row, int column)
    {
        Grid.SetRow(element, row);
        Grid.SetColumn(element, column);
        grid.Children.Add(element);
    }
}
