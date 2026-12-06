using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Carreer_manager.Components.MatchUi;

namespace Carreer_manager.Components;

/// <summary>
/// Saisie d'une évaluation subjective (ou d'une révision). L'auteur n'est pas saisi :
/// il est fourni par le service à partir de l'utilisateur authentifié.
/// </summary>
public static class RatingDialog
{
    public static async Task<PlayerMatchRating?> ShowAsync(
        XamlRoot root,
        IPlayerRatingService ratings,
        IReadOnlyList<PlayerMatchStatLine> participants,
        Guid matchId,
        PlayerMatchRating? previous = null)
    {
        var draft = new PlayerMatchRating
        {
            MatchId = matchId,
            PlayerId = previous?.PlayerId ?? Guid.Empty,
            Technical = previous?.Technical ?? 6,
            Tactical = previous?.Tactical ?? 6,
            Physical = previous?.Physical ?? 6,
            Mental = previous?.Mental ?? 6,
            Collective = previous?.Collective ?? 6,
            Overall = previous?.Overall ?? 6,
            OverallMethod = previous?.OverallMethod ?? RatingMethod.WeightedAverage,
            Comment = previous?.Comment ?? string.Empty,
            Observations = previous?.Observations ?? string.Empty
        };

        var player = new ComboBox
        {
            ItemsSource = participants,
            DisplayMemberPath = nameof(PlayerMatchStatLine.PlayerName),
            PlaceholderText = "Joueur ayant participé au match",
            IsEnabled = previous is null
        };
        player.SelectedItem = participants.FirstOrDefault(p => p.Performance.PlayerId == draft.PlayerId);

        NumberBox Criterion(double value) => DecimalBox(value, RatingCalculator.Min, RatingCalculator.Max, RatingCalculator.Step);
        var technical = Criterion(draft.Technical);
        var tactical = Criterion(draft.Tactical);
        var physical = Criterion(draft.Physical);
        var mental = Criterion(draft.Mental);
        var collective = Criterion(draft.Collective);
        var manual = new CheckBox { Content = "Saisir la note globale manuellement", IsChecked = draft.OverallMethod == RatingMethod.Manual };
        var overall = DecimalBox(draft.Overall, RatingCalculator.Min, RatingCalculator.Max, 0.1);
        var computed = new TextBlock { FontSize = 22, FontWeight = Microsoft.UI.Text.FontWeights.Bold, Foreground = Brush("CM.LightGreenBrush") };
        var comment = new TextBox { Text = draft.Comment, PlaceholderText = "Commentaire général", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60 };
        var observations = new TextBox { Text = draft.Observations, PlaceholderText = "Observations détaillées (points forts, axes de progrès…)", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 80 };
        var errors = ErrorText();

        void RefreshOverall()
        {
            bool isManual = manual.IsChecked == true;
            overall.Visibility = isManual ? Visibility.Visible : Visibility.Collapsed;
            computed.Visibility = isManual ? Visibility.Collapsed : Visibility.Visible;
            computed.Text = ratings.PreviewOverall(
                ReadDouble(technical) ?? 0, ReadDouble(tactical) ?? 0, ReadDouble(physical) ?? 0,
                ReadDouble(mental) ?? 0, ReadDouble(collective) ?? 0).ToString("0.0");
        }
        foreach (var box in new[] { technical, tactical, physical, mental, collective })
            box.ValueChanged += (_, _) => RefreshOverall();
        manual.Checked += (_, _) => RefreshOverall();
        manual.Unchecked += (_, _) => RefreshOverall();
        RefreshOverall();

        var content = new StackPanel { Spacing = 12, MinWidth = 500 };
        content.Children.Add(new TextBlock
        {
            Text = "Évaluation subjective de l'analyste ou du scout. Elle est enregistrée séparément des statistiques mesurées.",
            Style = (Style)Application.Current.Resources["CM.MutedText"],
            TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(Field("Joueur", player));
        content.Children.Add(TwoColumns(
            Field("Technique — qualité technique", technical), Field("Tactique — compréhension du jeu", tactical),
            Field("Physique — endurance et intensité", physical), Field("Mental — concentration et comportement", mental),
            Field("Collectif — contribution à l'équipe", collective), Field("Global — note générale du match", new StackPanel { Children = { computed, overall } })));
        content.Children.Add(manual);
        content.Children.Add(new TextBlock { Text = ratings.OverallMethodDescription, Style = (Style)Application.Current.Resources["CM.MutedText"], TextWrapping = TextWrapping.Wrap });
        content.Children.Add(Field("Commentaire", comment));
        content.Children.Add(Field("Observations", observations));
        content.Children.Add(errors);

        var dialog = Dialog(root, previous is null ? "Évaluer un joueur" : "Réviser l'évaluation", content);
        dialog.PrimaryButtonClick += (_, args) =>
        {
            draft.PlayerId = (player.SelectedItem as PlayerMatchStatLine)?.Performance.PlayerId ?? Guid.Empty;
            draft.Technical = ReadDouble(technical) ?? double.NaN;
            draft.Tactical = ReadDouble(tactical) ?? double.NaN;
            draft.Physical = ReadDouble(physical) ?? double.NaN;
            draft.Mental = ReadDouble(mental) ?? double.NaN;
            draft.Collective = ReadDouble(collective) ?? double.NaN;
            draft.OverallMethod = manual.IsChecked == true ? RatingMethod.Manual : RatingMethod.WeightedAverage;
            draft.Overall = draft.OverallMethod == RatingMethod.Manual ? ReadDouble(overall) ?? double.NaN : 0;
            draft.Comment = comment.Text;
            draft.Observations = observations.Text;

            var problems = new List<string>();
            if (draft.PlayerId == Guid.Empty) problems.Add("Choisissez un joueur.");
            if (draft.OverallMethod == RatingMethod.WeightedAverage)
                draft.Overall = ratings.PreviewOverall(draft.Technical, draft.Tactical, draft.Physical, draft.Mental, draft.Collective);
            problems.AddRange(RatingCalculator.Validate(draft));
            if (problems.Count > 0)
            {
                ShowErrors(errors, problems);
                args.Cancel = true;
            }
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? draft : null;
    }
}
