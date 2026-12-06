using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Carreer_manager.Components.MatchUi;

namespace Carreer_manager.Components;

/// <summary>
/// Saisie des statistiques objectives d'un joueur pour un match.
/// xG et distance vides = donnée non disponible.
/// </summary>
public static class PlayerPerformanceDialog
{
    public static async Task<MatchPerformance?> ShowAsync(
        XamlRoot root,
        IMatchEventService events,
        MatchOverview overview,
        MatchPerformance? existing = null)
    {
        var sides = new[] { TeamSide.Home, TeamSide.Away };
        var p = existing is null
            ? new MatchPerformance { MatchId = overview.Match.Id, IsStarter = true, MinutesPlayed = 90 }
            : Copy(existing);

        var side = new ComboBox { ItemsSource = sides.Select(overview.GetTeamName).ToList(), SelectedIndex = p.TeamSide.HasValue ? (int)p.TeamSide.Value : 0, IsEnabled = existing is null };
        var player = new ComboBox { DisplayMemberPath = nameof(Player.FullName), PlaceholderText = "Choisir un joueur", IsEnabled = existing is null };
        var starter = new CheckBox { Content = "Titulaire", IsChecked = p.IsStarter };
        var position = new TextBox { Text = p.Position, PlaceholderText = "GK, CB, CM, ST…", MaxLength = 10 };
        var number = IntBox(p.ShirtNumber, 1, 99);
        var minutes = IntBox(p.MinutesPlayed, 0, PerformanceRules.MaxMinutes);
        var goals = IntBox(p.Goals, 0, 20);
        var assists = IntBox(p.Assists, 0, 20);
        var shots = IntBox(p.Shots, 0, 50);
        var shotsOnTarget = IntBox(p.ShotsOnTarget, 0, 50);
        var passesCompleted = IntBox(p.PassesCompleted, 0, 300);
        var passesAttempted = IntBox(p.PassesAttempted, 0, 300);
        var progressive = IntBox(p.ProgressivePasses, 0, 100);
        var interceptions = IntBox(p.Interceptions, 0, 50);
        var tackles = IntBox(p.Tackles, 0, 50);
        var duelsWon = IntBox(p.DuelsWon, 0, 100);
        var duelsTotal = IntBox(p.DuelsTotal, 0, 100);
        var xg = DecimalBox(p.ExpectedGoals, 0, 10, 0.01);
        var distance = DecimalBox(p.DistanceKm, 0, PerformanceRules.MaxDistanceKm, 0.1);
        var errors = ErrorText();

        void LoadPlayers()
        {
            var list = events.GetSelectablePlayers(overview.Match.Id, sides[Math.Max(0, side.SelectedIndex)]);
            player.ItemsSource = list;
            player.SelectedItem = list.FirstOrDefault(x => x.Id == p.PlayerId);
        }
        side.SelectionChanged += (_, _) => LoadPlayers();
        LoadPlayers();

        var content = new StackPanel { Spacing = 12, MinWidth = 520 };
        content.Children.Add(TwoColumns(Field("Équipe", side), Field("Joueur", player)));
        content.Children.Add(TwoColumns(Field("Poste", position), Field("Numéro", number), Field("Minutes jouées", minutes), Field("Statut", starter)));
        content.Children.Add(TwoColumns(Field("Buts", goals), Field("Passes décisives", assists), Field("Tirs", shots), Field("Tirs cadrés", shotsOnTarget)));
        content.Children.Add(TwoColumns(Field("Passes réussies", passesCompleted), Field("Passes tentées", passesAttempted), Field("Passes progressives", progressive), Field("Interceptions", interceptions)));
        content.Children.Add(TwoColumns(Field("Tacles", tackles), Field("Duels gagnés", duelsWon), Field("Duels disputés", duelsTotal), Field("Distance (km, si disponible)", distance)));
        content.Children.Add(TwoColumns(Field("Expected Goals (si disponible)", xg), new Border()));
        content.Children.Add(errors);

        var dialog = Dialog(root, existing is null ? "Statistiques d'un joueur" : "Modifier les statistiques", content);
        dialog.PrimaryButtonClick += (_, args) =>
        {
            p.TeamSide = sides[Math.Max(0, side.SelectedIndex)];
            p.PlayerId = (player.SelectedItem as Player)?.Id ?? Guid.Empty;
            p.IsStarter = starter.IsChecked == true;
            p.Position = position.Text.Trim().ToUpperInvariant();
            p.ShirtNumber = ReadInt(number);
            p.MinutesPlayed = ReadInt(minutes) ?? 0;
            p.Goals = ReadInt(goals) ?? 0;
            p.Assists = ReadInt(assists) ?? 0;
            p.Shots = ReadInt(shots) ?? 0;
            p.ShotsOnTarget = ReadInt(shotsOnTarget) ?? 0;
            p.PassesCompleted = ReadInt(passesCompleted) ?? 0;
            p.PassesAttempted = ReadInt(passesAttempted) ?? 0;
            p.ProgressivePasses = ReadInt(progressive) ?? 0;
            p.Interceptions = ReadInt(interceptions) ?? 0;
            p.Tackles = ReadInt(tackles) ?? 0;
            p.DuelsWon = ReadInt(duelsWon) ?? 0;
            p.DuelsTotal = ReadInt(duelsTotal) ?? 0;
            p.ExpectedGoals = ReadDouble(xg);
            p.DistanceKm = ReadDouble(distance);

            var problems = PerformanceRules.Validate(p);
            if (problems.Count > 0)
            {
                ShowErrors(errors, problems);
                args.Cancel = true;
            }
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? p : null;
    }

    private static MatchPerformance Copy(MatchPerformance s) => new()
    {
        Id = s.Id, PlayerId = s.PlayerId, MatchId = s.MatchId, MatchDate = s.MatchDate, Opponent = s.Opponent,
        TeamSide = s.TeamSide, IsStarter = s.IsStarter, Position = s.Position, ShirtNumber = s.ShirtNumber,
        FormationX = s.FormationX, FormationY = s.FormationY, MinutesPlayed = s.MinutesPlayed, Goals = s.Goals,
        Assists = s.Assists, Shots = s.Shots, ShotsOnTarget = s.ShotsOnTarget, PassesCompleted = s.PassesCompleted,
        PassesAttempted = s.PassesAttempted, ProgressivePasses = s.ProgressivePasses, Interceptions = s.Interceptions,
        Tackles = s.Tackles, DuelsWon = s.DuelsWon, DuelsTotal = s.DuelsTotal, ExpectedGoals = s.ExpectedGoals,
        DistanceKm = s.DistanceKm
    };
}
