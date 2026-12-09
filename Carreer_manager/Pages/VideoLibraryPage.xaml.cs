using System.ComponentModel;
using System.Globalization;
using Carreer_manager.Components;
using Carreer_manager.Models;
using Carreer_manager.Services.Players;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

/// <summary>Carte de la vidéothèque ; la miniature se charge en arrière-plan.</summary>
public sealed class VideoCard : INotifyPropertyChanged
{
    public VideoCard(PlayerVideo video, string playerLine, string footer, string glyph, string platform)
    {
        Video = video;
        PlayerLine = playerLine;
        Footer = footer;
        Glyph = glyph;
        Platform = platform;
    }

    public PlayerVideo Video { get; }
    public string PlayerLine { get; }
    public string Footer { get; }
    public string Glyph { get; }
    public string Platform { get; }

    private ImageSource? _thumbnail;
    public ImageSource? Thumbnail
    {
        get => _thumbnail;
        set { _thumbnail = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Thumbnail))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public override string ToString() => $"{Video.Title}, {PlayerLine}";
}

public sealed partial class VideoLibraryPage : Page
{
    private const string All = "Tous";
    private static readonly string[] Sources = { All, "Fichiers", "YouTube", "TikTok", "Autres liens" };
    private bool _ready;
    private CancellationTokenSource? _delay;
    private CancellationTokenSource? _thumbs;

    public VideoLibraryPage()
    {
        InitializeComponent();
        UploadPanel.StaffMode = true;
        UploadPanel.Notify += (_, n) => Show(n.Severity, n.Message);
        UploadPanel.Submitted += (_, _) => { UploadCard.Visibility = Visibility.Collapsed; Search(); };
        Unloaded += (_, _) => _thumbs?.Cancel();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LevelFilter.ItemsSource = new[] { All }.Concat(Enum.GetValues<PlayerLevel>().Select(l => l.Label())).ToArray();
        LevelFilter.SelectedIndex = 0;
        SourceFilter.ItemsSource = Sources;
        SourceFilter.SelectedIndex = 0;
        try
        {
            PositionFilter.ItemsSource = new[] { All }.Concat(App.PlayerContent.GetPositions()).ToArray();
        }
        catch { PositionFilter.ItemsSource = new[] { All }; }
        PositionFilter.SelectedIndex = 0;
        AddButton.Visibility = App.PlayerContent.CanAddVideosForPlayers ? Visibility.Visible : Visibility.Collapsed;
        if (e.Parameter is Guid playerId && App.PlayerContent.CanAddVideosForPlayers)
        {
            UploadCard.Visibility = Visibility.Visible;
            UploadPanel.PresetPlayer(playerId);
        }
        _ready = true;
        Search();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e) =>
        UploadCard.Visibility = UploadCard.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;

    private void OnFilterChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_ready) Search();
    }

    private void OnSearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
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
            var cards = App.PlayerContent.SearchVideos(SearchBox.Text, level, position)
                .Select(ToCard)
                .Where(c => SourceFilter.SelectedIndex switch
                {
                    1 => !c.Video.IsLink,
                    2 => c.Platform == "YouTube",
                    3 => c.Platform == "TikTok",
                    4 => c.Video.IsLink && c.Platform is not ("YouTube" or "TikTok"),
                    _ => true
                })
                .ToArray();
            VideoGrid.ItemsSource = cards;
            CountText.Text = $"{cards.Length} vidéo(s)";
            MessageBar.IsOpen = false;
            if (cards.Length == 0)
                Show(InfoBarSeverity.Informational, "Aucune vidéo validée ne correspond à ces critères.");
            LoadThumbnails(cards);
        }
        catch (UnauthorizedAccessException ex) { Show(InfoBarSeverity.Warning, ex.Message); }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private static VideoCard ToCard(PlayerVideo v)
    {
        string platform = "Fichier";
        if (v.IsLink && VideoLinks.TryParse(v.Source, out VideoLinkInfo link)) platform = link.PlatformName;
        return new VideoCard(v,
            $"{v.PlayerName} · {v.ClubName}",
            $"{v.Position} · {v.Level.Label()} · {v.AddedAt.ToLocalTime().ToString("d MMM yyyy", CultureInfo.GetCultureInfo("fr-FR"))}",
            v.IsLink ? "" : "",
            platform);
    }

    private async void LoadThumbnails(IReadOnlyList<VideoCard> cards)
    {
        _thumbs?.Cancel();
        var cts = _thumbs = new CancellationTokenSource();
        foreach (VideoCard card in cards.Take(60))
        {
            if (cts.IsCancellationRequested) return;
            if (!card.Video.IsLink || !VideoLinks.TryParse(card.Video.Source, out VideoLinkInfo link)) continue;
            try
            {
                string? url = link.ThumbnailUrl ?? (await VideoLinks.FetchMetadataAsync(link, cts.Token))?.ThumbnailUrl;
                if (url is not null && !cts.IsCancellationRequested) card.Thumbnail = new BitmapImage(new Uri(url));
            }
            catch (OperationCanceledException) { return; }
            catch { /* miniature facultative */ }
        }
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
