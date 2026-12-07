using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Services;

public static class UiDialogs
{
    // Utilisation : bool ok = await UiDialogs.ConfirmAsync(this.XamlRoot, "Supprimer ?", "Cette action est définitive.");
    // Une seule boîte de dialogue peut être ouverte à la fois.
    public static async Task<bool> ConfirmAsync(
        XamlRoot xamlRoot,
        string title,
        string message,
        string confirmText = "Confirmer",
        string cancelText = "Annuler",
        bool destructive = false)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = xamlRoot,
            RequestedTheme = ElementTheme.Dark,
            Title = title,
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            PrimaryButtonText = confirmText,
            CloseButtonText = cancelText,
            DefaultButton = ContentDialogButton.Close
        };

        var brushKey = destructive ? "CmDangerBrush" : "CmPrimaryBrush";
        var style = new Style(typeof(Button))
        {
            BasedOn = (Style)Application.Current.Resources["DefaultButtonStyle"]
        };
        style.Setters.Add(new Setter(Control.BackgroundProperty, Application.Current.Resources[brushKey]));
        style.Setters.Add(new Setter(Control.ForegroundProperty, Application.Current.Resources["CmTextBrush"]));
        dialog.PrimaryButtonStyle = style;

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}