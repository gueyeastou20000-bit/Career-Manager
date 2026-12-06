using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Carreer_manager.Components.MatchUi;

namespace Carreer_manager.Components;

/// <summary>
/// Saisie d'une action spatiale (tir, passe clé…). Coordonnées dans le repère de l'équipe
/// du joueur : 0 = son but, 100 = but adverse ; Y de 0 (gauche) à 100 (droite).
/// </summary>
public static class PitchActionDialog
{
    public static async Task<PitchEvent?> ShowAsync(
        XamlRoot root,
        IReadOnlyList<PlayerMatchStatLine> participants,
        (double X, double Y)? start = null)
    {
        var types = Enum.GetValues<EventType>();
        var player = new ComboBox { ItemsSource = participants, DisplayMemberPath = nameof(PlayerMatchStatLine.PlayerName), PlaceholderText = "Joueur" };
        var type = new ComboBox { ItemsSource = types.Select(MatchPitchLabels.Action).ToList(), SelectedIndex = 0 };
        var minute = IntBox(null, 0, PerformanceRules.MaxMinutes);
        var startX = DecimalBox(start?.X ?? 80, 0, 100, 0.5);
        var startY = DecimalBox(start?.Y ?? 50, 0, 100, 0.5);
        var endX = DecimalBox(100, 0, 100, 0.5);
        var endY = DecimalBox(50, 0, 100, 0.5);
        var outcome = new ComboBox { ItemsSource = new[] { "Non précisé", "Réussi / cadré", "Manqué" }, SelectedIndex = 0 };
        var xg = DecimalBox(null, 0, 1, 0.01);
        var video = IntBox(0, 0, 100000);
        var errors = ErrorText();

        var content = new StackPanel { Spacing = 12, MinWidth = 480 };
        content.Children.Add(new TextBlock
        {
            Text = "Coordonnées de 0 à 100 dans le sens d'attaque du joueur (100 = but adverse). " +
                   "Les actions de l'équipe extérieure sont affichées en miroir.",
            Style = (Style)Application.Current.Resources["CM.MutedText"],
            TextWrapping = TextWrapping.Wrap
        });
        content.Children.Add(TwoColumns(Field("Joueur", player), Field("Type", type)));
        content.Children.Add(TwoColumns(Field("Départ X", startX), Field("Départ Y", startY), Field("Arrivée X", endX), Field("Arrivée Y", endY)));
        content.Children.Add(TwoColumns(Field("Minute", minute), Field("Résultat", outcome), Field("xG (tirs)", xg), Field("Horodatage vidéo (s)", video)));
        content.Children.Add(errors);

        PitchEvent? result = null;
        var dialog = Dialog(root, "Nouvelle action", content);
        dialog.PrimaryButtonClick += (_, args) =>
        {
            var line = player.SelectedItem as PlayerMatchStatLine;
            var problems = new List<string>();
            if (line is null) problems.Add("Choisissez un joueur.");
            var t = types[Math.Max(0, type.SelectedIndex)];
            double? xgValue = ReadDouble(xg);
            if (xgValue.HasValue && t != EventType.Shot) problems.Add("Le xG ne s'applique qu'aux tirs.");
            if (problems.Count > 0)
            {
                ShowErrors(errors, problems);
                args.Cancel = true;
                return;
            }

            result = new PitchEvent
            {
                MatchPerformanceId = line!.Performance.Id,
                Type = t,
                StartX = ReadDouble(startX) ?? 0,
                StartY = ReadDouble(startY) ?? 0,
                EndX = ReadDouble(endX) ?? 0,
                EndY = ReadDouble(endY) ?? 0,
                Minute = ReadInt(minute),
                IsSuccessful = outcome.SelectedIndex switch { 1 => true, 2 => false, _ => null },
                ExpectedGoals = xgValue,
                VideoTimestampSec = ReadInt(video) ?? 0
            };
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? result : null;
    }
}
