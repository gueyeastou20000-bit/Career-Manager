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
