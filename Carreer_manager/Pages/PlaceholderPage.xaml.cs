
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class PlaceholderPage : Page
{
    public PlaceholderPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        string routeKey = e.Parameter as string ?? "Unknown";

        var route = Services.Navigation.NavigationCatalog.AllRoutes
            .FirstOrDefault(r =>
                string.Equals(
                    r.Key,
                    routeKey,
                    StringComparison.OrdinalIgnoreCase));

        if (route is null)
        {
            SectionText.Text = "CAREER MANAGER";
            TitleText.Text = "Module inconnu";
            DescriptionText.Text =
                "Cette route n'est pas définie dans le catalogue.";

            return;
        }

        SectionText.Text = route.Section.ToUpperInvariant();
        TitleText.Text = route.Title;

        DescriptionText.Text = route.Key switch
        {
            "Players" =>
                "Consultez les profils des joueurs et leurs statistiques.",

            "PitchMap" =>
                "Analysez les événements et les actions sur le terrain.",

            "Reports" =>
                "Consultez et préparez les rapports de scouting.",

            "ScoutAssistant" =>
                "Assistant IA destiné au scouting : questions sur les joueurs suivis et les rapports.",

            "MyProfile" =>
                "Consultez et gérez votre profil de joueur.",

            "MyStats" =>
                "Retrouvez vos statistiques et vos matchs.",

            "AuditTickets" =>
                "Suivez les demandes de contrôle qualité.",

            "UsersRoles" =>
                "Gérez les utilisateurs et leurs rôles.",

            "AdminAssistant" =>
                "Assistant IA d'administration : aide au contrôle qualité et à la gestion des comptes.",

            _ =>
                "Cet espace accueillera prochainement les fonctionnalités du module."
        };

        if (route.Key is "ScoutAssistant" or "AdminAssistant")
        {
            StatusText.Text = "Désactivé : l'accès de ce rôle aux données IA est verrouillé";
            FooterText.Text =
                "Par sécurité, l'assistant refuse tout accès aux données tant que les règles " +
                "d'autorisation de ce rôle ne sont pas définies (seule l'Analyse IA Manager est ouverte).";
        }
    }
}
