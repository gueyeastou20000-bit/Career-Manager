using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Models;
using Carreer_manager.Services.Media;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class HomePage : Page
{
    public HomePage()
    {
        InitializeComponent();
        System.Diagnostics.Debug.WriteLine("[DIAG HomePage] 1. HomePage instanciée.");
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        try
        {
            System.Diagnostics.Debug.WriteLine("[DIAG HomePage] 2. Chargement des données Manager commencé.");
            await LoadDashboardAsync();
        }
        catch (Exception ex)
        {
            string err = $"Exception dans HomePage :\nType: {ex.GetType().FullName}\nMessage: {ex.Message}\nStack: {ex.StackTrace}";
            System.Diagnostics.Debug.WriteLine($"[DIAG ERROR HomePage] {err}");
            WelcomeSubtitle.Text = $"Erreur de chargement : {ex.Message}";
        }
    }

    private async Task LoadDashboardAsync()
    {
        UserDto? user = App.SessionService.CurrentUser;
        if (user is not null)
        {
            WelcomeTitle.Text = $"Bienvenue, {user.FullName}";
            ApplyRoleLayout(user);
            System.Diagnostics.Debug.WriteLine($"[DIAG HomePage] Utilisateur connecté : Id={user.Id}, Role={user.Role}");
        }

        bool hasScope = App.PlayerAccess.HasReadableScope;
        System.Diagnostics.Debug.WriteLine($"[DIAG HomePage] HasReadableScope = {hasScope}");

        if (!hasScope)
        {
            SquadCountText.Text = "0 Joueur";
            PrimaryClubText.Text = "Non associé";
            EmptySquadText.Visibility = Visibility.Visible;
            PlayerCardsGrid.ItemsSource = Array.Empty<PlayerCardViewModel>();
            return;
        }

        IReadOnlyList<Player> players = App.PlayerAccess.SearchAccessiblePlayers(limit: 50);
        System.Diagnostics.Debug.WriteLine($"[DIAG HomePage] Nombre de joueurs récupérés : {players.Count}");
        SquadCountText.Text = players.Count switch
        {
            0 => "0 Joueur",
            1 => "1 Joueur",
            _ => $"{players.Count} Joueurs"
        };

        string primaryClubName = "Arsenal";
        if (user is not null)
        {
            Guid? primaryClubId = App.Users.GetPrimaryClubId(user.Id);
            if (primaryClubId is Guid clubId && App.Clubs.GetById(clubId) is Club club)
            {
                primaryClubName = club.Name;
            }
        }
        PrimaryClubText.Text = primaryClubName;

        var cards = players.Select(p => new PlayerCardViewModel(
            p.Id,
            p.FullName,
            string.IsNullOrWhiteSpace(p.PrimaryPosition) ? "Poste non défini" : p.PrimaryPosition,
            string.IsNullOrWhiteSpace(p.CurrentClub) ? primaryClubName : p.CurrentClub,
            EntityImageSource.Player(p.PhotoPath)
        )).ToArray();

        PlayerCardsGrid.ItemsSource = cards;
        EmptySquadText.Visibility = cards.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        System.Diagnostics.Debug.WriteLine("[DIAG HomePage] Dashboard affiché avec succès.");
    }

    /// <summary>
    /// Adapte l'en-tête au rôle et n'affiche que les raccourcis vers des modules
    /// présents dans le menu de ce rôle.
    /// </summary>
    private void ApplyRoleLayout(UserDto user)
    {
        (string label, string subtitle) = user.Role switch
        {
            Carreer_manager.Domain.Enums.UserRole.Manager => ("ESPACE MANAGER", "Gestion de l'effectif et suivi des performances."),
            Carreer_manager.Domain.Enums.UserRole.Player => ("ESPACE JOUEUR", "Votre profil, vos statistiques et vos matchs."),
            Carreer_manager.Domain.Enums.UserRole.Scout => ("ESPACE SCOUT", "Suivi des matchs, des performances et rapports de scouting."),
            Carreer_manager.Domain.Enums.UserRole.VideoAnalyst => ("ESPACE ANALYSE VIDÉO", "Analyse des matchs et des actions sur le terrain."),
            Carreer_manager.Domain.Enums.UserRole.DataModerator => ("ESPACE MODÉRATION", "Contrôle qualité des données et suivi des matchs."),
            Carreer_manager.Domain.Enums.UserRole.SystemAdmin => ("ESPACE ADMINISTRATION", "Gestion des utilisateurs, des rôles et des données."),
            _ => ("CAREER MANAGER", "Suivi des joueurs et des performances.")
        };
        SpaceLabel.Text = label;
        WelcomeSubtitle.Text = subtitle;

        var keys = MainWindow.TryMapNavigationRole(user.Role, out var navigationRole)
            ? Services.Navigation.NavigationCatalog.GetRoutesForRole(navigationRole).Select(r => r.Key).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>();
        PlayersShortcut.Visibility = keys.Contains("Players") ? Visibility.Visible : Visibility.Collapsed;
        MatchesShortcut.Visibility = keys.Contains("Matches") ? Visibility.Visible : Visibility.Collapsed;
        HistoryShortcut.Visibility = keys.Contains("PerformanceHistory") ? Visibility.Visible : Visibility.Collapsed;
        PitchShortcut.Visibility = keys.Contains("PitchMap") ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnGoToPlayersClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(PlayersPage));
    private void OnGoToMatchesClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(MatchesPage));
    private void OnGoToHistoryClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(PerformanceHistoryPage));
    private void OnGoToPitchClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(PitchMapPage));

    private void OnPlayerItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is PlayerCardViewModel card)
        {
            Frame.Navigate(typeof(PlayersPage), card.Id);
        }
    }

    public sealed record PlayerCardViewModel(
        Guid Id,
        string FullName,
        string PrimaryPosition,
        string CurrentClub,
        ImageSource ImageSource);
}
