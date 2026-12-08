using System.Globalization;
using Carreer_manager.Components;
using Carreer_manager.Models;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed record VideoCard(PlayerVideo Video, string PlayerLine, string Footer, string Glyph) { public override string ToString() => $"{Video.Title}, {PlayerLine}"; }

public sealed partial class VideoLibraryPage : Page
{
    private const string All = "Tous";
    private bool _ready;
    private CancellationTokenSource? _delay;

    public VideoLibraryPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LevelFilter.ItemsSource = new[] { All }.Concat(Enum.GetValues<PlayerLevel>().Select(l => l.Label())).ToArray();
        LevelFilter.SelectedIndex = 0;
        try
        {
            PositionFilter.ItemsSource = new[] { All }.Concat(App.PlayerContent.GetPositions()).ToArray();
        }
        catch { PositionFilter.ItemsSource = new[] { All }; }
        PositionFilter.SelectedIndex = 0;
        _ready = true;
        Search();
    }

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) Search();
    }

    private void OnSearchChanged(object sender, TextChangedEventArgs e)
    {
        _delay?.Cancel();
        _delay = new CancellationTokenSource();
        var token = _delay.Token;
        _ = Task.Delay(300, token).ContinueWith(t =>
        {
            if (!t.IsCanceled) DispatcherQueue.TryEnqueue(Search);
        }, TaskScheduler.Default);
    }

    private void Search()
    {
        try
        {
            PlayerLevel? level = LevelFilter.SelectedIndex > 0 ? (PlayerLevel)(LevelFilter.SelectedIndex - 1) : null;
            string? position = PositionFilter.SelectedIndex > 0 ? PositionFilter.SelectedItem as string : null;
            var videos = App.PlayerContent.SearchVideos(SearchBox.Text, level, position);
            VideoGrid.ItemsSource = videos.Select(v => new VideoCard(v,
                $"{v.PlayerName} · {v.ClubName}",
                $"{v.Position} · {v.Level.Label()} · {v.AddedAt.ToLocalTime().ToString("d MMM yyyy", CultureInfo.GetCultureInfo("fr-FR"))}" + (v.IsLink ? " · lien" : string.Empty),
                v.IsLink ? "" : "")).ToArray();
            CountText.Text = $"{videos.Count} vidéo(s)";
            MessageBar.IsOpen = false;
            if (videos.Count == 0)
                Show(InfoBarSeverity.Informational, "Aucune vidéo validée ne correspond à ces critères.");
        }
        catch (UnauthorizedAccessException ex) { Show(InfoBarSeverity.Warning, ex.Message); }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private async void OnVideoClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not VideoCard card) return;
        string? error = await VideoPlayback.OpenAsync(card.Video, XamlRoot);
        if (error is not null) Show(InfoBarSeverity.Warning, error);
    }

    private void Show(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }
}
