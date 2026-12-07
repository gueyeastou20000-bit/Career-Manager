using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

/// <summary>
/// Consultation et saisie des rapports de scouting. La liste des joueurs passe par
/// PlayerAccessService : seuls les joueurs du périmètre du compte sont proposés.
/// </summary>
public sealed partial class ScoutReportsPage : Page
{
    public ScoutReportsPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        LoadPlayers();
    }

    private void LoadPlayers()
    {
        MessageBar.IsOpen = false;
        if (!App.PlayerAccess.HasReadableScope)
        {
            PlayerPicker.IsEnabled = false;
            FormPanel.Visibility = Visibility.Collapsed;
            ReportsList.ItemsSource = Array.Empty<ReportItem>();
            ShowMessage(InfoBarSeverity.Informational,
                "Votre rôle n'a pas de périmètre joueur : aucun joueur ne peut être consulté ici. " +
                "Un manager doit vous associer à un club pour accéder aux rapports.");
            return;
        }

        try
        {
            IReadOnlyList<Player> players = App.PlayerAccess.SearchAccessiblePlayers(limit: 50);
            PlayerPicker.ItemsSource = players;
            if (players.Count > 0)
                PlayerPicker.SelectedIndex = 0;
            else
                ShowMessage(InfoBarSeverity.Informational, "Aucun joueur dans votre périmètre.");
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, $"Impossible de charger les joueurs : {ex.Message}");
        }
    }

    private void OnPlayerChanged(object sender, SelectionChangedEventArgs e) => LoadReports();

    private void LoadReports()
    {
        if (PlayerPicker.SelectedItem is not Player player)
        {
            ReportsList.ItemsSource = Array.Empty<ReportItem>();
            return;
        }

        try
        {
            var reports = App.ScoutingReports.GetByPlayerIdBounded(player.Id, 50);
            ReportsTitle.Text = $"RAPPORTS — {player.FullName.ToUpperInvariant()} ({reports.Count})";
            ReportsList.ItemsSource = reports.Select(ToItem).ToArray();
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, $"Impossible de charger les rapports : {ex.Message}");
        }
    }

    private static ReportItem ToItem(ScoutingReport report)
    {
        string author = App.Users.FindById(report.AuthorId)?.FullName ?? "Auteur inconnu";
        double average = (report.TechnicalRating + report.TacticalRating + report.PhysicalRating + report.MentalRating) / 4.0;
        return new ReportItem(
            $"{report.CreatedAt.ToLocalTime():dd/MM/yyyy HH:mm} · {author} · moyenne {average:0.0}/10",
            $"Technique {report.TechnicalRating} · Tactique {report.TacticalRating} · Physique {report.PhysicalRating} · Mental {report.MentalRating}",
            string.IsNullOrWhiteSpace(report.QualitativeNotes) ? "Aucune observation." : report.QualitativeNotes);
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        UserDto? user = App.SessionService.CurrentUser;
        if (user is null || PlayerPicker.SelectedItem is not Player player)
        {
            ShowMessage(InfoBarSeverity.Warning, "Choisissez d'abord un joueur.");
            return;
        }

        int[] ratings = { Rating(TechnicalBox), Rating(TacticalBox), Rating(PhysicalBox), Rating(MentalBox) };
        if (ratings.Any(r => r is < 1 or > 10))
        {
            ShowMessage(InfoBarSeverity.Warning, "Chaque note doit être comprise entre 1 et 10.");
            return;
        }

        string notes = NotesBox.Text.Trim();
        if (notes.Length < 5)
        {
            ShowMessage(InfoBarSeverity.Warning, "Ajoutez une observation d'au moins 5 caractères.");
            return;
        }

        try
        {
            App.PlayerAccess.GetAccessiblePlayer(player.Id); // revérifie le périmètre avant écriture
            App.ScoutingReports.Add(new ScoutingReport
            {
                PlayerId = player.Id,
                AuthorId = user.Id,
                TechnicalRating = ratings[0],
                TacticalRating = ratings[1],
                PhysicalRating = ratings[2],
                MentalRating = ratings[3],
                QualitativeNotes = notes
            });
            NotesBox.Text = string.Empty;
            ShowMessage(InfoBarSeverity.Success, "Rapport enregistré.");
            LoadReports();
        }
        catch (Exception ex)
        {
            ShowMessage(InfoBarSeverity.Error, $"Enregistrement impossible : {ex.Message}");
        }
    }

    private static int Rating(NumberBox box) => double.IsNaN(box.Value) ? 0 : (int)Math.Round(box.Value);

    private void ShowMessage(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }

    public sealed record ReportItem(string Header, string Ratings, string Notes);
}
