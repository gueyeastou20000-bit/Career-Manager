using System;
using System.Collections.Generic;
using Carreer_manager.Pages;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace Carreer_manager;

public sealed partial class MainWindow : Window
{
    // Catalogue de routes : Tag du menu -> (page, titre affiché dans l'en-tête).
    // Quand un membre livre sa page, il remplace PlaceholderPage par la sienne.
    private static readonly Dictionary<string, (Type Page, string Title)> Routes = new()
    {
        ["dashboard"] = (typeof(HomePage), "Tableau de bord"),
        ["players"]   = (typeof(PlaceholderPage), "Joueurs"),
        ["matches"]   = (typeof(PlaceholderPage), "Matchs"),
        ["reports"]   = (typeof(PlaceholderPage), "Rapports"),
        ["ai"]        = (typeof(PlaceholderPage), "Assistant IA"),
        ["settings"]  = (typeof(PlaceholderPage), "Paramètres"),
    };

    public MainWindow()
    {
        InitializeComponent();

        // Pas de barre de titre : le contenu occupe toute la fenêtre.
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        ApplyCaptionButtonColors();

        NavigateTo("dashboard");
    }

    // Boutons réduire / agrandir / fermer en blanc sur fond sombre.
    private void ApplyCaptionButtonColors()
    {
        var titleBar = AppWindow.TitleBar;
        var transparent = Color.FromArgb(0, 0, 0, 0);

        titleBar.ButtonBackgroundColor = transparent;
        titleBar.ButtonInactiveBackgroundColor = transparent;
        titleBar.ButtonForegroundColor = Colors.White;
        titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 154, 163, 159);
        titleBar.ButtonHoverBackgroundColor = Color.FromArgb(60, 255, 255, 255);
        titleBar.ButtonHoverForegroundColor = Colors.White;
        titleBar.ButtonPressedBackgroundColor = Color.FromArgb(100, 255, 255, 255);
        titleBar.ButtonPressedForegroundColor = Colors.White;
    }

    // Point d'intégration pour l'authentification (membre 3).
    public void SetSession(string name, string role)
    {
        SessionNameText.Text = name;
        SessionRoleText.Text = role;
    }

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string tag)
        {
            NavigateTo(tag);
        }
    }

    private void NavigateTo(string tag)
    {
        if (!Routes.TryGetValue(tag, out var route))
        {
            return;
        }

        PageTitleText.Text = route.Title;
        NavFrame.Navigate(route.Page, route.Title);
    }
}