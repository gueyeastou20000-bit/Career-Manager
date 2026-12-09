using System.Globalization;
using Carreer_manager.Components;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed record ModerationItem(Guid Id, string Title, string Detail, string Meta, PlayerVideo? Video = null) { public override string ToString() => $"{Title}, {Detail}"; }

public sealed partial class ModerationPage : Page
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public ModerationPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Load();
    }

    private void Load()
    {
        try
        {
            var players = App.PlayerContent.GetPendingPlayers();
            PlayersList.ItemsSource = players.Select(p => new ModerationItem(p.PlayerId,
                $"{p.FullName} — {p.Level.Label()}",
                $"{p.Position} · {p.Club} · né(e) le {p.BirthDate.ToString("d MMM yyyy", Fr)}",
                $"Compte : {(p.AccountEmail.Length > 0 ? p.AccountEmail : "aucun")}" +
                (p.CreatedAt is DateTimeOffset c ? $" · inscrit le {c.ToLocalTime().ToString("d MMM yyyy", Fr)}" : string.Empty) +
                " · valider active aussi le compte")).ToArray();

            var videos = App.PlayerContent.GetPendingVideos();
            VideosList.ItemsSource = videos.Select(v => new ModerationItem(v.Id,
                $"{v.Title} — {v.PlayerName}",
                string.IsNullOrWhiteSpace(v.Description) ? "Sans description" : v.Description,
                $"{(v.IsLink ? v.Source : Path.GetFileName(v.Source))} · {v.Level.Label()} · {v.ClubName} · {v.AddedAt.ToLocalTime().ToString("d MMM yyyy", Fr)}",
                v)).ToArray();

            var matches = App.PlayerContent.GetPendingMatches();
            MatchesList.ItemsSource = matches.Select(m => new ModerationItem(m.Id,
                $"{m.HomeTeam} {m.HomeScore} - {m.AwayScore} {m.AwayTeam}",
                $"Déclaré par {m.PlayerName} : {m.MinutesPlayed} min, {m.Goals} but(s), {m.Assists} passe(s) D" +
                (string.IsNullOrWhiteSpace(m.Notes) ? string.Empty : $" · « {m.Notes} »"),
                $"{m.CompetitionLabel} · joué le {m.PlayedOn.ToString("d MMM yyyy", Fr)}")).ToArray();

            PlayersTab.Header = $"Fiches joueurs ({players.Count})";
            VideosTab.Header = $"Vidéos ({videos.Count})";
            MatchesTab.Header = $"Matchs déclarés ({matches.Count})";
            PlayersListEmpty.Visibility = players.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            VideosListEmpty.Visibility = videos.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            MatchesListEmpty.Visibility = matches.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) { }

    private void OnApproveClick(object sender, RoutedEventArgs e) => Review(sender, true);
    private void OnRejectClick(object sender, RoutedEventArgs e) => Review(sender, false);

    private void Review(object sender, bool approve)
    {
        if (sender is not Button { Tag: string kind }) return;
        ListView list = kind switch { "Players" => PlayersList, "Videos" => VideosList, _ => MatchesList };
        if (list.SelectedItem is not ModerationItem item)
        {
            Show(InfoBarSeverity.Warning, "Sélectionnez un élément à traiter.");
            return;
        }
        try
        {
            switch (kind)
            {
                case "Players": App.PlayerContent.ReviewPlayer(item.Id, approve); break;
                case "Videos": App.PlayerContent.ReviewVideo(item.Id, approve); break;
                default: App.PlayerContent.ReviewMatch(item.Id, approve, CommentBox.Text); break;
            }
            CommentBox.Text = string.Empty;
            Load();
            Show(InfoBarSeverity.Success, $"{item.Title} : {(approve ? "validé" : "rejeté")}.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private async void OnWatchClick(object sender, RoutedEventArgs e)
    {
        if (VideosList.SelectedItem is not ModerationItem { Video: PlayerVideo video })
        {
            Show(InfoBarSeverity.Warning, "Sélectionnez une vidéo.");
            return;
        }
        string? error = await VideoPlayback.OpenAsync(video, XamlRoot);
        if (error is not null) Show(InfoBarSeverity.Warning, error);
    }

    private void Show(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }
}
