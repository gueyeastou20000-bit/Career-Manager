using Carreer_manager.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Pages;

public sealed partial class HomePage : Page
{
    public HomePage()
    {
        InitializeComponent();
    }

    // TEST : à retirer quand les vraies fonctionnalités seront branchées.
    private void OnAiStartClick(object sender, RoutedEventArgs e)
        => UiNotifications.Success("Assistant IA", "Cette fonctionnalité arrive bientôt.");

    private async void OnDetailsClick(object sender, RoutedEventArgs e)
    {
        bool ok = await UiDialogs.ConfirmAsync(XamlRoot, "Ouvrir le match ?", "Voulez-vous afficher les détails du match ?");
        if (ok)
        {
            UiNotifications.Show("Match", "Ouverture des détails...");
        }
    }
}