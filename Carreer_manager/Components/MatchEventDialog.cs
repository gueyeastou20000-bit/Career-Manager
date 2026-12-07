using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Carreer_manager.Components.MatchUi;

namespace Carreer_manager.Components;

/// <summary>
/// Saisie d'un événement de match. Les champs joueur s'adaptent au type choisi.
/// </summary>
public static class MatchEventDialog
{
    public static async Task<MatchEvent?> ShowAsync(
        XamlRoot root,
        IMatchEventService service,
        MatchOverview overview,
        MatchEvent? existing = null)
    {
        var types = Enum.GetValues<MatchEventType>();
        var sides = new[] { TeamSide.Home, TeamSide.Away };
        // Copie de travail : l'événement affiché n'est pas modifié si la saisie est annulée.
        var result = existing is null
            ? new MatchEvent { MatchId = overview.Match.Id }
            : new MatchEvent
            {
                Id = existing.Id, MatchId = existing.MatchId, Type = existing.Type, Side = existing.Side,
                PlayerId = existing.PlayerId, RelatedPlayerId = existing.RelatedPlayerId,
                Minute = existing.Minute, AddedTime = existing.AddedTime, Sequence = existing.Sequence,
                PitchX = existing.PitchX, PitchY = existing.PitchY, Description = existing.Description,
                CreatedAt = existing.CreatedAt
            };

        var type = new ComboBox { ItemsSource = types.Select(MatchLabels.EventType).ToList(), SelectedIndex = Array.IndexOf(types, result.Type) };
        var side = new ComboBox { ItemsSource = sides.Select(overview.GetTeamName).ToList(), SelectedIndex = result.Side.HasValue ? (int)result.Side.Value : 0 };
        var player = new ComboBox { DisplayMemberPath = nameof(Player.FullName), PlaceholderText = "Choisir un joueur" };
        var related = new ComboBox { DisplayMemberPath = nameof(Player.FullName), PlaceholderText = "Aucun" };
        var clearRelated = new Button { Content = "Retirer", Style = (Style)Application.Current.Resources["CM.SecondaryButton"] };
        clearRelated.Click += (_, _) => related.SelectedItem = null;
        var minute = IntBox(existing?.Minute, 0, MatchEventRules.MaxMinute);
        var added = IntBox(existing?.AddedTime ?? 0, 0, MatchEventRules.MaxAddedTime);
        // Position facultative, repère de l'équipe (100 = but adverse) ; affichée sur le terrain.
        var pitchX = DecimalBox(result.PitchX, 0, 100, 0.5);
        var pitchY = DecimalBox(result.PitchY, 0, 100, 0.5);
        var description = new TextBox { Text = result.Description, PlaceholderText = "Précision facultative (ex. tête, pied gauche…)" };
        var errors = ErrorText();

        var sideField = Field("Équipe", side);
        var playerField = Field("Joueur", player);
        var relatedRow = new Grid { ColumnSpacing = 8 };
        relatedRow.ColumnDefinitions.Add(new ColumnDefinition());
        relatedRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        relatedRow.Children.Add(related);
        Grid.SetColumn(clearRelated, 1);
        relatedRow.Children.Add(clearRelated);
        var relatedField = Field("Joueur associé", relatedRow);

        MatchEventType SelectedType() => types[Math.Max(0, type.SelectedIndex)];

        void LoadPlayers()
        {
            var list = service.GetSelectablePlayers(overview.Match.Id, sides[Math.Max(0, side.SelectedIndex)]);
            Guid? keepPlayer = (player.SelectedItem as Player)?.Id ?? result.PlayerId;
            Guid? keepRelated = (related.SelectedItem as Player)?.Id ?? result.RelatedPlayerId;
            player.ItemsSource = list;
            related.ItemsSource = list;
            player.SelectedItem = list.FirstOrDefault(p => p.Id == keepPlayer);
            related.SelectedItem = list.FirstOrDefault(p => p.Id == keepRelated);
        }

        void RefreshFields()
        {
            var t = SelectedType();
            bool neutral = MatchEventRules.IsNeutral(t);
            sideField.Visibility = neutral ? Visibility.Collapsed : Visibility.Visible;
            playerField.Visibility = neutral ? Visibility.Collapsed : Visibility.Visible;
            relatedField.Visibility = MatchEventRules.AllowsRelatedPlayer(t) ? Visibility.Visible : Visibility.Collapsed;
            ((TextBlock)playerField.Children[0]).Text = MatchEventRules.PlayerLabel(t);
            ((TextBlock)relatedField.Children[0]).Text = MatchEventRules.RelatedPlayerLabel(t);
        }

        type.SelectionChanged += (_, _) => RefreshFields();
        side.SelectionChanged += (_, _) => { player.SelectedItem = null; related.SelectedItem = null; result.PlayerId = null; result.RelatedPlayerId = null; LoadPlayers(); };
        LoadPlayers();
        RefreshFields();

        var content = new StackPanel { Spacing = 12, MinWidth = 480 };
        content.Children.Add(TwoColumns(Field("Type d'événement", type), sideField));
        content.Children.Add(TwoColumns(Field("Minute", minute), Field("Temps additionnel", added)));
        content.Children.Add(playerField);
        content.Children.Add(relatedField);
        content.Children.Add(TwoColumns(
            Field("Position X sur le terrain (0-100, facultatif)", pitchX),
            Field("Position Y sur le terrain (0-100, facultatif)", pitchY)));
        content.Children.Add(Field("Description", description));
        content.Children.Add(errors);

        var dialog = Dialog(root, existing is null ? "Nouvel événement" : "Modifier l'événement", content);
        dialog.PrimaryButtonClick += (_, args) =>
        {
            var t = SelectedType();
            bool neutral = MatchEventRules.IsNeutral(t);
            result.Type = t;
            result.Side = neutral ? null : sides[Math.Max(0, side.SelectedIndex)];
            result.PlayerId = neutral ? null : (player.SelectedItem as Player)?.Id;
            result.RelatedPlayerId = MatchEventRules.AllowsRelatedPlayer(t) ? (related.SelectedItem as Player)?.Id : null;
            result.Minute = ReadInt(minute) ?? -1;
            result.AddedTime = ReadInt(added) ?? 0;
            result.Description = description.Text;
            result.PitchX = ReadDouble(pitchX);
            result.PitchY = ReadDouble(pitchY);
            if (result.PitchX.HasValue != result.PitchY.HasValue)
            {
                ShowErrors(errors, new[] { "Renseignez les deux coordonnées ou aucune." });
                args.Cancel = true;
                return;
            }

            var problems = MatchEventRules.Validate(result);
            if (problems.Count > 0)
            {
                ShowErrors(errors, problems);
                args.Cancel = true;
            }
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? result : null;
    }
}
