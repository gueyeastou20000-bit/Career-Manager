using Carreer_manager.Enums;
using Carreer_manager.Pages;
using Carreer_manager.Services.Moderation;
using Carreer_manager.Services.Players;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Carreer_manager.Components;

/// <summary>
/// Envoi d'une vidéo : glisser-déposer, sélection de fichier ou lien en ligne (YouTube, TikTok…)
/// avec aperçu et titre récupérés automatiquement.
/// Mode joueur : la vidéo part en validation. Mode staff : on choisit le joueur, la vidéo est publiée.
/// </summary>
public sealed partial class VideoUploadPanel : UserControl
{
    private List<AiPickItem> _players = new();
    private Guid? _playerId;
    private CancellationTokenSource? _previewCts;
    private bool _titleWasAuto;

    public VideoUploadPanel()
    {
        InitializeComponent();
    }

    /// <summary>Vrai : le staff choisit un joueur ; faux : la vidéo concerne le joueur connecté.</summary>
    public bool StaffMode
    {
        get => PlayerSearch.Visibility == Visibility.Visible;
        set
        {
            PlayerSearch.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            SubmitText.Text = value ? "Publier la vidéo" : "Envoyer pour validation";
            if (value && _players.Count == 0) LoadPlayers();
        }
    }

    /// <summary>Message de résultat (succès ou erreur) à afficher par la page.</summary>
    public event EventHandler<(InfoBarSeverity Severity, string Message)>? Notify;

    /// <summary>Déclenché après un envoi réussi.</summary>
    public event EventHandler? Submitted;

    public void PresetPlayer(Guid playerId)
    {
        if (_players.Count == 0) LoadPlayers();
        if (_players.FirstOrDefault(p => p.Id == playerId) is { } item)
        {
            _playerId = item.Id;
            PlayerSearch.Text = item.Label;
        }
    }

    private void LoadPlayers()
    {
        try
        {
            var clubs = App.Clubs.GetAll().ToDictionary(c => c.Id, c => c.Name);
            _players = App.Players.GetAll()
                .Where(p => p.Status != ValidationStatus.Rejected)
                .OrderBy(p => p.FullName)
                .Select(p =>
                {
                    string club = p.ClubId is Guid id && clubs.TryGetValue(id, out string? n) ? n : p.CurrentClub;
                    string label = $"{p.FullName} · {p.PrimaryPosition} · {club}";
                    return new AiPickItem(p.Id, label, label.ToLowerInvariant());
                }).ToList();
        }
        catch { _players = new(); }
    }

    private void PlayerSearch_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        _playerId = null;
        string[] terms = sender.Text.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        sender.ItemsSource = terms.Length == 0 ? null : _players.Where(p => terms.All(t => p.Search.Contains(t))).Take(12).ToList();
    }

    private void PlayerSearch_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is AiPickItem item) _playerId = item.Id;
    }

    // ---------------------------------------------------------------- Fichier

    private async void Browse_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker { SuggestedStartLocation = PickerLocationId.VideosLibrary };
            foreach (string ext in PlayerContentService.SupportedVideoExtensions) picker.FileTypeFilter.Add(ext);
            if (App.MainAppWindow is not null)
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainAppWindow));
            StorageFile? file = await picker.PickSingleFileAsync();
            if (file is not null) UseFile(file.Path);
        }
        catch (Exception ex) { Notify?.Invoke(this, (InfoBarSeverity.Error, "Sélection impossible : " + ex.Message)); }
    }

    private void DropZone_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems) || e.DataView.Contains(StandardDataFormats.WebLink) || e.DataView.Contains(StandardDataFormats.Text))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = "Déposer la vidéo";
            DropZone.BorderBrush = (Brush)Application.Current.Resources["CmAccentBrush"];
        }
    }

    private void DropZone_DragLeave(object sender, DragEventArgs e) =>
        DropZone.BorderBrush = (Brush)Application.Current.Resources["CM.BorderLightBrush"];

    private async void DropZone_Drop(object sender, DragEventArgs e)
    {
        DropZone_DragLeave(sender, e);
        try
        {
            if (e.DataView.Contains(StandardDataFormats.StorageItems))
            {
                var items = await e.DataView.GetStorageItemsAsync();
                if (items.OfType<StorageFile>().FirstOrDefault() is { } file) UseFile(file.Path);
            }
            else if (e.DataView.Contains(StandardDataFormats.WebLink))
                SourceBox.Text = (await e.DataView.GetWebLinkAsync()).AbsoluteUri;
            else if (e.DataView.Contains(StandardDataFormats.Text))
                SourceBox.Text = (await e.DataView.GetTextAsync()).Trim();
        }
        catch (Exception ex) { Notify?.Invoke(this, (InfoBarSeverity.Error, "Dépôt impossible : " + ex.Message)); }
    }

    private void UseFile(string path)
    {
        if (!PlayerContentService.SupportedVideoExtensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
        {
            Notify?.Invoke(this, (InfoBarSeverity.Warning, "Format non pris en charge. Formats acceptés : " + string.Join(", ", PlayerContentService.SupportedVideoExtensions)));
            return;
        }
        SourceBox.Text = path;
    }

    // ---------------------------------------------------------------- Aperçu

    private async void SourceBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _previewCts?.Cancel();
        string text = SourceBox.Text.Trim().Trim('"');
        if (text.Length == 0) { PreviewCard.Visibility = Visibility.Collapsed; return; }

        var cts = _previewCts = new CancellationTokenSource();
        PreviewImage.Source = null;
        PreviewCard.Visibility = Visibility.Visible;

        if (Path.IsPathRooted(text))
        {
            var info = new FileInfo(text);
            PreviewGlyph.Glyph = "";
            PreviewPlatform.Text = "Fichier vidéo";
            PreviewTitle.Text = info.Name;
            PreviewDetail.Text = info.Exists ? $"{info.Length / (1024.0 * 1024.0):0.#} Mo · sera copié dans le dossier média" : "Fichier introuvable";
            SetAutoTitle(Path.GetFileNameWithoutExtension(text));
            return;
        }

        if (!VideoLinks.TryParse(text, out VideoLinkInfo link))
        {
            PreviewPlatform.Text = "Lien non reconnu";
            PreviewTitle.Text = text;
            PreviewDetail.Text = "Collez un lien complet (https://…) ou choisissez un fichier.";
            return;
        }

        PreviewGlyph.Glyph = "";
        PreviewPlatform.Text = link.PlatformName;
        PreviewTitle.Text = link.Url;
        PreviewDetail.Text = link.CanEmbed ? "Lecture directement dans l'application" : "S'ouvrira dans le navigateur";
        if (link.ThumbnailUrl is { } thumb) PreviewImage.Source = new BitmapImage(new Uri(thumb));

        try
        {
            await Task.Delay(350, cts.Token);
            VideoLinkMetadata? meta = await VideoLinks.FetchMetadataAsync(link, cts.Token);
            if (cts.IsCancellationRequested || meta is null) return;
            if (meta.ThumbnailUrl is { } t) PreviewImage.Source = new BitmapImage(new Uri(t));
            if (!string.IsNullOrWhiteSpace(meta.Title))
            {
                PreviewTitle.Text = meta.Title;
                SetAutoTitle(meta.Title);
            }
            if (!string.IsNullOrWhiteSpace(meta.Author)) PreviewDetail.Text = $"{meta.Author} · {PreviewDetail.Text}";
        }
        catch (OperationCanceledException) { }
    }

    private void SetAutoTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(TitleBox.Text) || _titleWasAuto)
        {
            TitleBox.Text = title.Length > 120 ? title[..120] : title;
            _titleWasAuto = true;
        }
    }

    // ---------------------------------------------------------------- Envoi

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        SubmitButton.IsEnabled = false;
        Busy.IsActive = true;
        try
        {
            string title = TitleBox.Text, source = SourceBox.Text, description = DescriptionBox.Text;
            if (StaffMode)
            {
                if (_playerId is not Guid playerId) throw new ArgumentException("Choisissez le joueur dans la liste.");
                await Task.Run(() => App.PlayerContent.AddVideoForPlayer(playerId, title, source, description));
                Notify?.Invoke(this, (InfoBarSeverity.Success, "Vidéo publiée dans la vidéothèque."));
            }
            else
            {
                await Task.Run(() => App.PlayerContent.SubmitVideo(title, source, description));
                Notify?.Invoke(this, (InfoBarSeverity.Success, "Vidéo envoyée : elle sera visible après validation par un modérateur."));
            }
            TitleBox.Text = SourceBox.Text = DescriptionBox.Text = string.Empty;
            _titleWasAuto = false;
            Submitted?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            Notify?.Invoke(this, (InfoBarSeverity.Warning, ex.Message));
        }
        finally
        {
            SubmitButton.IsEnabled = true;
            Busy.IsActive = false;
        }
    }

    public void SetEnabled(bool enabled)
    {
        SubmitButton.IsEnabled = enabled;
        DropZone.AllowDrop = enabled;
    }
}
