using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using System.Globalization;
using System.Diagnostics;
using Microsoft.UI.Xaml.Media.Imaging;
using Carreer_manager.Services.Media;

namespace Carreer_manager.Pages;

public sealed partial class PlayersPage : Page
{
    private bool _isInitializing;
    private Guid? _selectedPlayerId;
    private const int PageSize = 50;

    public PlayersPage()
    {
        InitializeComponent();
        _isInitializing = true;
        PositionBox.Items.Add("Tous les postes");
        PositionBox.SelectedIndex = 0;
        StatusBox.Items.Add("Tous les statuts");
        foreach (ValidationStatus status in Enum.GetValues<ValidationStatus>())
            StatusBox.Items.Add(status.Label());
        StatusBox.SelectedIndex = 0;
        _isInitializing = false;
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (e.Parameter is Guid playerId)
        {
            _selectedPlayerId = playerId;
        }
        LoadPlayers();
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (!_isInitializing)
            LoadPlayers();
    }

    private void FilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_isInitializing)
            LoadPlayers();
    }

    private void RefreshButton_Click(object sender, RoutedEventArgs e) => LoadPlayers();

    private void AiReport_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedPlayerId is Guid id)
            Frame.Navigate(typeof(AiStudioPage), new AiStudioRequest("Report", PlayerId: id));
    }

    private void AiCompare_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedPlayerId is Guid id)
            Frame.Navigate(typeof(AiStudioPage), new AiStudioRequest("Compare", PlayerId: id));
    }

    private void LoadPlayers()
    {
        if (!App.PlayerAccess.HasReadableScope)
        {
            LoadingRing.IsActive = false;
            LoadingRing.Visibility = Visibility.Collapsed;
            SearchBox.IsEnabled = false;
            PositionBox.IsEnabled = false;
            StatusBox.IsEnabled = false;
            PlayerList.IsEnabled = false;
            PlayerList.ItemsSource = Array.Empty<Player>();
            PlayerList.Visibility = Visibility.Visible;
            CountText.Text = "Consultation indisponible";
            ListMessage.Text = "Aucune donnée chargée : aucune session ou aucun périmètre joueur autorisé.";
            ErrorBar.Severity = InfoBarSeverity.Warning;
            ErrorBar.Message = "Accès suspendu : session, rôle ou périmètre joueur/club non valide.";
            ErrorBar.IsOpen = true;
            ClearDetails("Accès aux joueurs non autorisé");
            return;
        }

        LoadingRing.IsActive = true;
        LoadingRing.Visibility = Visibility.Visible;
        PlayerList.Visibility = Visibility.Collapsed;
        ErrorBar.IsOpen = false;
        try
        {
            string? position = PositionBox.SelectedIndex > 0
                ? PositionBox.SelectedItem as string
                : null;
            // L'index 0 est « Tous les statuts » ; les suivants suivent l'ordre de l'enum.
            ValidationStatus[] statuses = Enum.GetValues<ValidationStatus>();
            ValidationStatus? status = StatusBox.SelectedIndex > 0 && StatusBox.SelectedIndex <= statuses.Length
                ? statuses[StatusBox.SelectedIndex - 1]
                : null;
            IReadOnlyList<Player> players = App.PlayerAccess.SearchAccessiblePlayers(
                name: SearchBox.Text,
                status: status,
                limit: PageSize,
                primaryPosition: position);

            string? previousPosition = position;
            _isInitializing = true;
            PositionBox.Items.Clear();
            PositionBox.Items.Add("Tous les postes");
            foreach (string availablePosition in players
                         .Select(p => p.PrimaryPosition)
                         .Where(p => !string.IsNullOrWhiteSpace(p))
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(p => p, StringComparer.CurrentCultureIgnoreCase))
            {
                PositionBox.Items.Add(availablePosition);
            }
            PositionBox.SelectedIndex = 0;
            if (previousPosition is not null)
            {
                for (int i = 1; i < PositionBox.Items.Count; i++)
                {
                    if (string.Equals(PositionBox.Items[i] as string, previousPosition, StringComparison.OrdinalIgnoreCase))
                    {
                        PositionBox.SelectedIndex = i;
                        break;
                    }
                }
            }
            _isInitializing = false;

            PlayerList.ItemsSource = players;
            PlayerList.Visibility = Visibility.Visible;
            CountText.Text = players.Count == PageSize
                ? $"Joueurs — {players.Count} affichés (limite de consultation)"
                : $"Joueurs — {players.Count}";
            ListMessage.Text = players.Count == 0
                ? "Aucun joueur ne correspond aux critères."
                : players.Count == PageSize
                    ? "Résultats limités à 50. Affinez la recherche pour réduire la liste."
                    : string.Empty;

            if (_selectedPlayerId is { } selectedId)
            {
                Player? selected = players.FirstOrDefault(p => p.Id == selectedId);
                if (selected is not null)
                    PlayerList.SelectedItem = selected;
                else
                {
                    _selectedPlayerId = null;
                    ClearDetails("Sélectionnez un joueur");
                }
            }
        }
        catch (Exception ex)
        {
            PlayerList.ItemsSource = Array.Empty<Player>();
            CountText.Text = "Joueurs";
            ListMessage.Text = "La liste n’a pas pu être chargée.";
            ErrorBar.Message = $"Impossible de charger les joueurs : {ex.Message}";
            ErrorBar.IsOpen = true;
        }
        finally
        {
            _isInitializing = false;
            LoadingRing.IsActive = false;
            LoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private void PlayerList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (PlayerList.SelectedItem is Player player)
            LoadDetails(player.Id);
    }

    private void LoadDetails(Guid playerId)
    {
        ErrorBar.IsOpen = false;
        try
        {
            Player player = App.PlayerAccess.GetAccessiblePlayer(playerId);

            _selectedPlayerId = player.Id;
            PlayerPortrait.Source = EntityImageSource.Player(player.PhotoPath);
            PlayerPortrait.Visibility = Visibility.Visible;
            DetailName.Text = player.FullName;
            AiActions.Visibility = App.FootballAi.IsAllowed ? Visibility.Visible : Visibility.Collapsed;
            AgeText.Text = $"Poste : {player.PrimaryPosition}";
            BirthText.Text = player.BirthDate == default
                ? "Date de naissance : non renseignée"
                : $"Date de naissance : {player.BirthDate:dd/MM/yyyy} · {player.CalculateAge()} ans";
            FootText.Text = $"Pied préféré : {player.StrongFoot}";
            ClubText.Text = string.IsNullOrWhiteSpace(player.CurrentClub)
                ? "Club : non renseigné"
                : $"Club : {player.CurrentClub}";
            StatusText.Text = $"Statut : {player.Status.Label()}";

            var stats = App.PlayerSeasonStats.GetByPlayerIdBounded(player.Id, limit: 20)
                .Select(s => new SeasonStatDisplay(
                    s.Season,
                    s.Competition,
                    $"{s.MatchesPlayed} matchs · {s.MinutesPlayed} min · {s.Goals} buts · {s.Assists} passes décisives · passes {s.PassCompletionRate.ToString("0.#", CultureInfo.CurrentCulture)}% · xG {s.ExpectedGoals.ToString("0.00", CultureInfo.CurrentCulture)}"))
                .ToArray();
            SeasonStatsList.ItemsSource = stats;
            StatsEmptyText.Visibility = stats.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

            var history = App.PerformanceHistoryService.GetSeasonSummaries(player.Id);
            if (history.Count > 0)
            {
                SeasonStatsList.ItemsSource = stats.Concat(history.Select(s => new SeasonStatDisplay(
                    s.Season,
                    "Historique des matchs terminés",
                    $"{s.Totals.Matches} matchs · {s.Totals.Minutes} min · {s.Totals.Goals} buts · {s.Totals.Assists} passes décisives · note moyenne {s.RatingLabel}"))).ToArray();
                StatsEmptyText.Visibility = Visibility.Collapsed;
            }
            DetailPanel.Visibility = Visibility.Visible;
            EmptyDetailHint.Visibility = Visibility.Collapsed;
            LoadMedia(player.Id);
        }
        catch (Exception ex)
        {
            ErrorBar.Message = $"Impossible de charger la fiche du joueur : {ex.Message}";
            ErrorBar.IsOpen = true;
        }
    }

    private void ClearDetails(string message)
    {
        DetailName.Text = message;
        PlayerPortrait.Visibility = Visibility.Collapsed;
        DetailPanel.Visibility = Visibility.Collapsed;
        EmptyDetailHint.Visibility = Visibility.Visible;
        SeasonStatsList.ItemsSource = Array.Empty<SeasonStatDisplay>();
        MediaPanel.Visibility = Visibility.Collapsed;
    }

    private void PlayerPortrait_ImageFailed(object sender, ExceptionRoutedEventArgs e)
    {
        PlayerPortrait.Source = EntityImageSource.Player(null);
    }

    private void LoadMedia(Guid playerId)
    {
        MediaPanel.Visibility = Visibility.Visible;
        bool manager = App.SessionService.CurrentRole is Carreer_manager.Domain.Enums.UserRole.Manager
                or Carreer_manager.Domain.Enums.UserRole.Admin or Carreer_manager.Domain.Enums.UserRole.SystemAdmin
            && App.PlayerAccess.CanManagePlayer(playerId);
        MediaManagerControls.Visibility = manager ? Visibility.Visible : Visibility.Collapsed;
        MediaGallery.Items.Clear();
        try
        {
            var entries = App.PlayerMediaService.GetForPlayer(playerId);
            MediaMessage.Text = entries.Count == 0 ? "Aucune photo ou vidéo enregistrée." : string.Empty;
            foreach (var entry in entries)
            {
                var tile = new StackPanel { Spacing = 6, Width = 210, Margin = new Thickness(4) };
                tile.Children.Add(new TextBlock
                {
                    Text = entry.Media.Description ?? (entry.Media.MediaType == PlayerMediaType.Photo ? "Photo" : "Vidéo"),
                    TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap
                });
                if (!entry.FileExists)
                {
                    tile.Children.Add(new TextBlock { Text = $"Fichier absent : {entry.ResolvedPath}", TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap });
                }
                else if (entry.Media.MediaType == PlayerMediaType.Photo)
                {
                    try
                    {
                        tile.Children.Add(new Image
                        {
                            Source = new BitmapImage(new Uri(entry.ResolvedPath)),
                            Width = 190,
                            Height = 130,
                            Stretch = Microsoft.UI.Xaml.Media.Stretch.UniformToFill
                        });
                    }
                    catch (Exception imageError)
                    {
                        tile.Children.Add(new TextBlock { Text = $"Photo illisible : {imageError.Message}", TextWrapping = Microsoft.UI.Xaml.TextWrapping.Wrap });
                    }
                }
                else
                {
                    var play = new Button { Content = "Lire la vidéo" };
                    play.Click += (_, _) =>
                    {
                        try { OpenVideo(entry.ResolvedPath); }
                        catch (Exception ex) { ErrorBar.Message = ex.Message; ErrorBar.IsOpen = true; }
                    };
                    tile.Children.Add(play);
                }
                if (manager)
                {
                    var remove = new Button { Content = "Retirer la référence" };
                    remove.Click += (_, _) => RemoveMedia(entry.Media.Id);
                    tile.Children.Add(remove);
                }
                MediaGallery.Items.Add(tile);
            }
        }
        catch (Exception ex)
        {
            MediaMessage.Text = $"Impossible de charger les références média : {ex.Message}";
        }
    }

    private void AddMedia_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedPlayerId is not Guid playerId) return;
        try
        {
            PlayerMediaType type = MediaTypeBox.SelectedIndex == 1 ? PlayerMediaType.Video : PlayerMediaType.Photo;
            _ = App.PlayerMediaService.AddReference(playerId, MediaPathBox.Text, type, MediaDescriptionBox.Text);
            MediaPathBox.Text = string.Empty;
            MediaDescriptionBox.Text = string.Empty;
            LoadMedia(playerId);
            ErrorBar.IsOpen = false;
        }
        catch (Exception ex)
        {
            ErrorBar.Severity = InfoBarSeverity.Error;
            ErrorBar.Message = $"Référence média non ajoutée : {ex.Message}";
            ErrorBar.IsOpen = true;
        }
    }

    private void RemoveMedia(Guid mediaId)
    {
        if (_selectedPlayerId is not Guid playerId) return;
        var dialog = new ContentDialog
        {
            Title = "Retirer la référence ?",
            Content = "Seule la référence sera supprimée de Career Manager. Le fichier original ne sera pas effacé.",
            PrimaryButtonText = "Retirer",
            CloseButtonText = "Annuler",
            XamlRoot = XamlRoot
        };
        _ = ConfirmRemoveAsync(dialog, mediaId, playerId);
    }

    private async Task ConfirmRemoveAsync(ContentDialog dialog, Guid mediaId, Guid playerId)
    {
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        try { App.PlayerMediaService.RemoveReference(mediaId); LoadMedia(playerId); }
        catch (Exception ex) { ErrorBar.Message = $"Référence non retirée : {ex.Message}"; ErrorBar.IsOpen = true; }
    }

    private static void OpenVideo(string path)
    {
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { throw new InvalidOperationException($"La vidéo n’a pas pu être ouverte : {ex.Message}", ex); }
    }

    public sealed record SeasonStatDisplay(string Season, string Competition, string Summary);

}

