using Carreer_manager.Components;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class PitchMapPage : Page
{
    private bool _loading;

    public PitchMapPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        RenderTacticalPitch();
    }

    private void FormationPicker_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // SelectionChanged se déclenche pendant InitializeComponent(), avant que
        // SquadSummaryText et LineupList soient créés : le premier rendu se fait
        // dans OnNavigatedTo.
        if (!_loading && SquadSummaryText is not null && LineupList is not null)
            RenderTacticalPitch();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e)
    {
        RenderTacticalPitch();
    }

    private void RenderTacticalPitch()
    {
        _loading = true;
        try
        {
            if (!App.PlayerAccess.HasReadableScope)
            {
                SquadSummaryText.Text = "Accès non autorisé";
                LineupList.ItemsSource = Array.Empty<LineupItem>();
                return;
            }

            IReadOnlyList<Player> accessiblePlayers = App.PlayerAccess.SearchAccessiblePlayers(limit: 11);
            string formation = (FormationPicker.SelectedItem as ComboBoxItem)?.Tag as string ?? "4-3-3";
            SquadSummaryText.Text = $"Effectif : {accessiblePlayers.Count} joueur(s) positionné(s) sur le schéma {formation}";

            var slots = FormationLayout.Slots(formation);
            var pitchPlayers = new List<PitchPlayer>();
            var lineupItems = new List<LineupItem>();

            for (int i = 0; i < accessiblePlayers.Count; i++)
            {
                Player player = accessiblePlayers[i];
                (double x, double y) = i < slots.Count ? slots[i] : (50.0, 50.0);
                int number = i + 1;

                pitchPlayers.Add(new PitchPlayer(
                    Guid.NewGuid(),
                    player.Id,
                    player.FullName,
                    TeamSide.Home,
                    number,
                    player.PrimaryPosition ?? "MIL",
                    x,
                    y
                ));

                lineupItems.Add(new LineupItem(
                    number,
                    player.FullName,
                    string.IsNullOrWhiteSpace(player.PrimaryPosition) ? "Poste non défini" : player.PrimaryPosition,
                    player.Status.Label()
                ));
            }

            var overview = new MatchOverview(
                new Match { Status = MatchStatus.Scheduled },
                null,
                new ClubReference(Guid.NewGuid(), null, "Arsenal", null),
                new ClubReference(Guid.NewGuid(), null, "Adversaire", null)
            );
            var teamStats = new MatchTeamStatistics(null, null);

            var pitchData = new MatchPitchData(
                overview,
                pitchPlayers,
                Array.Empty<PitchAction>(),
                Array.Empty<PitchEventMarker>(),
                teamStats
            );

            TacticalPitch.Render(pitchData, PitchLayers.Formations);
            LineupList.ItemsSource = lineupItems;
        }
        catch (Exception ex)
        {
            SquadSummaryText.Text = $"Erreur d'affichage : {ex.Message}";
        }
        finally
        {
            _loading = false;
        }
    }

    public sealed record LineupItem(int Number, string FullName, string Position, string Status);
}
