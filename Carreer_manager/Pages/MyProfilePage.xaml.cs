using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Media;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

/// <summary>
/// Profil du joueur lié au compte connecté (lecture seule, via PlayerAccessService).
/// </summary>
public sealed partial class MyProfilePage : Page
{
    private Guid? _playerId;

    public MyProfilePage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        Load();
    }

    private void Load()
    {
        MessageBar.IsOpen = false;
        UserDto? user = App.SessionService.CurrentUser;
        if (user is null)
        {
            ShowMessage(InfoBarSeverity.Warning, "Aucune session active.");
            return;
        }

        AccountNameText.Text = user.FullName;
        AccountEmailText.Text = user.Email;
        AccountLastLoginText.Text = user.LastLoginAt is DateTimeOffset last
            ? $"Dernière connexion : {last.ToLocalTime():dd/MM/yyyy HH:mm}"
            : "Première connexion";

        try
        {
            Player? player = App.PlayerAccess.HasReadableScope
                ? App.PlayerAccess.SearchAccessiblePlayers(limit: 1).FirstOrDefault()
                : null;
            if (player is null)
            {
                ProfileCard.Visibility = Visibility.Collapsed;
                StatsButton.IsEnabled = false;
                DetailsButton.IsEnabled = false;
                ShowMessage(InfoBarSeverity.Informational,
                    "Aucun profil joueur n'est encore lié à votre compte. Contactez votre club ou un administrateur.");
                return;
            }

            _playerId = player.Id;
            ProfileCard.Visibility = Visibility.Visible;
            NameText.Text = player.FullName;
            PositionText.Text = $"Poste : {(string.IsNullOrWhiteSpace(player.PrimaryPosition) ? "non défini" : player.PrimaryPosition)}";
            ClubText.Text = $"Club : {(string.IsNullOrWhiteSpace(player.CurrentClub) ? "non renseigné" : player.CurrentClub)}";
            BirthText.Text = player.BirthDate == DateOnly.MinValue
                ? "Date de naissance : inconnue"
                : $"Né le {player.BirthDate:dd/MM/yyyy} ({player.CalculateAge()} ans)";
            FootText.Text = $"Pied fort : {FootLabel(player.StrongFoot)}";
            StatusText.Text = $"Statut du profil : {player.Status.Label()}";
            PhotoImage.Source = EntityImageSource.Player(player.PhotoPath);
        }
        catch (Exception ex)
        {
            ProfileCard.Visibility = Visibility.Collapsed;
            ShowMessage(InfoBarSeverity.Error, $"Impossible de charger le profil : {ex.Message}");
        }
    }

    private static string FootLabel(string foot) => foot?.Trim().ToLowerInvariant() switch
    {
        "right" or "droit" => "droit",
        "left" or "gauche" => "gauche",
        "both" or "les deux" => "les deux",
        null or "" => "non renseigné",
        _ => foot
    };

    private void ShowMessage(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }

    private void OnStatsClick(object sender, RoutedEventArgs e) => Frame.Navigate(typeof(PerformanceHistoryPage));

    private void OnDetailsClick(object sender, RoutedEventArgs e)
    {
        if (_playerId is Guid id)
            Frame.Navigate(typeof(PlayersPage), id);
    }
}
