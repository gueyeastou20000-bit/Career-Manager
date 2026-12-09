using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Media.Core;

namespace Carreer_manager.Components;

/// <summary>Ouvre une vidéo joueur : lecture intégrée pour un fichier local, navigateur pour un lien.</summary>
public static class VideoPlayback
{
    public static async Task<string?> OpenAsync(PlayerVideo video, XamlRoot xamlRoot)
    {
        if (video.IsLink)
        {
            if (Services.Players.VideoLinks.TryParse(video.Source, out var link) && link.EmbedUrl is { } embed)
                return await ShowEmbeddedAsync(video, link, embed, xamlRoot);
            bool launched = await Windows.System.Launcher.LaunchUriAsync(new Uri(video.Source));
            return launched ? null : "Impossible d'ouvrir le lien de la vidéo.";
        }
        if (!File.Exists(video.Source))
            return $"Fichier vidéo introuvable : {video.Source}";

        var player = new MediaPlayerElement
        {
            AreTransportControlsEnabled = true,
            AutoPlay = true,
            Width = 720,
            Height = 405,
            Source = MediaSource.CreateFromUri(new Uri(video.Source))
        };
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(player);
        content.Children.Add(new TextBlock
        {
            Text = $"{video.PlayerName} · {video.ClubName} · {video.Position}" +
                   (string.IsNullOrWhiteSpace(video.Description) ? string.Empty : $"\n{video.Description}"),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8
        });
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = video.Title,
            Content = content,
            CloseButtonText = "Fermer"
        };
        dialog.Resources["ContentDialogMaxWidth"] = 800.0;
        dialog.Closed += (_, _) =>
        {
            player.MediaPlayer?.Pause();
            player.Source = null;
        };
        await dialog.ShowAsync();
        return null;
    }

    /// <summary>Lecteur intégré de la plateforme (YouTube, TikTok, Vimeo…) dans l'application.</summary>
    private static async Task<string?> ShowEmbeddedAsync(PlayerVideo video, Services.Players.VideoLinkInfo link, string embedUrl, XamlRoot xamlRoot)
    {
        bool vertical = link.Platform is Services.Players.VideoPlatform.TikTok or Services.Players.VideoPlatform.Instagram;
        var web = new WebView2 { Width = vertical ? 360 : 760, Height = vertical ? 640 : 428 };
        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(web);
        content.Children.Add(new TextBlock
        {
            Text = $"{link.PlatformName} · {video.PlayerName} · {video.ClubName} · {video.Position}" +
                   (string.IsNullOrWhiteSpace(video.Description) ? string.Empty : $"\n{video.Description}"),
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8
        });
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = video.Title,
            Content = content,
            PrimaryButtonText = $"Ouvrir sur {link.PlatformName}",
            CloseButtonText = "Fermer"
        };
        dialog.Resources["ContentDialogMaxWidth"] = 860.0;
        dialog.Resources["ContentDialogMaxHeight"] = 900.0;
        web.CoreWebView2Initialized += (view, args) =>
        {
            if (args.Exception is not null || web.CoreWebView2 is null) return;
            web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            // Les liens cliqués dans le lecteur s'ouvrent dans le navigateur, pas dans l'application.
            web.CoreWebView2.NewWindowRequested += (core, request) =>
            {
                request.Handled = true;
                if (Uri.TryCreate(request.Uri, UriKind.Absolute, out Uri? target) && target.Scheme == Uri.UriSchemeHttps)
                    _ = Windows.System.Launcher.LaunchUriAsync(target);
            };
        };
        web.Source = new Uri(embedUrl);
        dialog.Closed += (_, _) => web.Close();
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            await Windows.System.Launcher.LaunchUriAsync(new Uri(link.Url));
        return null;
    }

    /// <summary>Affiche la proposition de l'IA ; renvoie true si l'utilisateur la garde.</summary>
    public static async Task<bool> ConfirmAiProposalAsync(XamlRoot xamlRoot, string proposal)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            Title = "Proposition de l'IA",
            Content = new ScrollViewer
            {
                MaxHeight = 420,
                Content = new TextBlock { Text = proposal, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true }
            },
            PrimaryButtonText = "Remplacer mon texte",
            CloseButtonText = "Garder mon texte",
            DefaultButton = ContentDialogButton.Primary
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
