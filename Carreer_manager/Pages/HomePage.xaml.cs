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
            LoadSideKpis();
            System.Diagnostics.Debug.WriteLine($"[DIAG HomePage] Utilisateur connecté : Id={user.Id}, Role={user.Role}");
        }

        bool hasScope = App.PlayerAccess.HasReadableScope;
        System.Diagnostics.Debug.WriteLine($"[DIAG HomePage] HasReadableScope = {hasScope}");

        if (!hasScope)
        {
            SquadCountText.Text = "0";
            PrimaryClubText.Text = "Aucun périmètre joueur";
            EmptySquadText.Visibility = Visibility.Visible;
            PlayerCardsGrid.ItemsSource = Array.Empty<PlayerCardViewModel>();
            return;
        }

        IReadOnlyList<Player> players = App.PlayerAccess.SearchAccessiblePlayers(limit: 50);
        System.Diagnostics.Debug.WriteLine($"[DIAG HomePage] Nombre de joueurs récupérés : {players.Count}");
        SquadCountText.Text = players.Count.ToString();

        string primaryClubName = "Tous clubs";
        if (user is not null)
        {
            Guid? primaryClubId = App.Users.GetPrimaryClubId(user.Id);
            if (primaryClubId is Guid clubId && App.Clubs.GetById(clubId) is Club club)
            {
                primaryClubName = club.Name;
            }
        }
        PrimaryClubText.Text = "Club : " + primaryClubName;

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
            Carreer_manager.Domain.Enums.UserRole.Admin => ("ESPACE ADMINISTRATION", "Gestion des utilisateurs, des rôles et des données."),
            Carreer_manager.Domain.Enums.UserRole.Analyst => ("ESPACE ANALYSE", "Analyse des matchs, des compétitions et des performances."),
            _ => ("CAREER MANAGER", "Suivi des joueurs et des performances.")
        };
        SpaceLabel.Text = label;
        WelcomeSubtitle.Text = subtitle;

        var routes = MainWindow.TryMapNavigationRole(user.Role, out var navigationRole)
            ? Services.Navigation.NavigationCatalog.GetRoutesForRole(navigationRole)
            : Array.Empty<Services.Navigation.AppRoute>();
        ShortcutGrid.ItemsSource = routes
            .Where(r => r.Key is not ("Home" or "Settings"))
            .Select(r => new HomeShortcut(r.Key, r.Title, string.IsNullOrEmpty(r.Glyph) ? "\uE73E" : r.Glyph, DescribeRoute(r.Key)))
            .ToArray();
    }

    private static string DescribeRoute(string key) => key switch
    {
        "Players" => "Profils, statistiques et médias des joueurs.",
        "Matches" => "Calendrier, résultats, import et notation.",
        "PerformanceHistory" => "Courbes d'évolution et notes.",
        "PitchMap" => "Terrain tactique et actions.",
        "CompetitionAnalysis" => "Classements, forme et tendances.",
        "Videos" => "Vidéos joueurs, YouTube, TikTok…",
        "Reports" => "Rapports de scouting et suivis.",
        "ScoutAssistant" => "Rapports, comparaisons et analyses IA.",
        "ManagerAssistant" => "Analyse IA de l'effectif.",
        "MyProfile" => "Votre fiche joueur.",
        "MyStats" => "Vos statistiques et matchs.",
        "MyContent" => "Publier vidéos (fichier ou lien) et matchs.",
        "Moderation" => "Valider vidéos, matchs et profils.",
        "AuditTickets" => "Contrôle qualité des données.",
        "UsersRoles" => "Comptes, rôles et accès.",
        _ => "Ouvrir le module."
    };

    private void OnShortcutClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is HomeShortcut shortcut && App.MainAppWindow is MainWindow window)
            window.OpenRoute(shortcut.Key);
    }

    private void LoadSideKpis()
    {
        // Matchs
        try
        {
            var matches = App.Matches.Search(new MatchSearchCriteria());
            MatchCountText.Text = matches.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
            int played = matches.Count(m => m.HomeScore is not null && m.AwayScore is not null);
            MatchDetailText.Text = $"{played} joués · {matches.Count - played} à venir";
            var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
            var recent = matches.Take(5).Select(m => new HomeMatchLine(
                $"{m.HomeTeamName} – {m.AwayTeamName}",
                $"{m.KickoffAt.ToLocalTime().ToString("d MMM yyyy", fr)}{(string.IsNullOrWhiteSpace(m.Round) ? "" : " · " + m.Round)}",
                m.HomeScore is int h && m.AwayScore is int a ? $"{h} - {a}" : "à venir")).ToArray();
            RecentMatchesList.ItemsSource = recent;
            NoMatchText.Visibility = recent.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch
        {
            MatchCountText.Text = "–";
            NoMatchText.Visibility = Visibility.Visible;
        }

        // Vidéos : validées pour le staff, en attente pour les modérateurs
        try
        {
            var pending = App.PlayerContent.GetPendingVideos();
            VideoKpiLabel.Text = "VIDÉOS À VALIDER";
            VideoCountText.Text = pending.Count.ToString();
            VideoDetailText.Text = pending.Count == 0 ? "Rien en attente" : "En attente de modération";
        }
        catch
        {
            try
            {
                var videos = App.PlayerContent.SearchVideos(null, null, null);
                VideoCountText.Text = videos.Count.ToString();
                int links = videos.Count(v => v.IsLink);
                VideoDetailText.Text = $"{links} liens en ligne · {videos.Count - links} fichiers";
            }
            catch
            {
                VideoCountText.Text = "–";
                VideoDetailText.Text = "Non disponible pour ce rôle";
            }
        }

        // IA
        bool hasKey = App.AiSettings.HasApiKey;
        string model = App.AiSettings.GetModelId();
        AiStatusText.Text = hasKey ? "Prête" : "À configurer";
        AiStatusText.Foreground = (Brush)Application.Current.Resources[hasKey ? "CM.LightGreenBrush" : "CM.WarningBrush"];
        AiModelText.Text = hasKey
            ? Services.AI.Configuration.AiModelCatalog.Describe(model) + (Services.AI.Configuration.AiModelCatalog.IsFree(model) ? " (gratuit)" : "")
            : "Collez votre clé dans le fichier .ai-key";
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

public sealed record HomeShortcut(string Key, string Title, string Glyph, string Description);

public sealed record HomeMatchLine(string Teams, string Detail, string Score);
