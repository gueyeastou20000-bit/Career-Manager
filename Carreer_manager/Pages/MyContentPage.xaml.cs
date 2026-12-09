using System.Globalization;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed record SubmissionItem(string Glyph, string Title, string Detail, string Status, DateTimeOffset Date) { public override string ToString() => $"{Title}, {Status}"; }

public sealed partial class MyContentPage : Page
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

    public MyContentPage()
    {
        InitializeComponent();
        UploadPanel.StaffMode = false;
        UploadPanel.Notify += (_, n) => Show(n.Severity, n.Message);
        UploadPanel.Submitted += (_, _) => Load();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        MatchDatePicker.MaxDate = DateTimeOffset.Now;
        Load();
    }

    private void Load()
    {
        try
        {
            var player = App.PlayerContent.GetMyPlayer();
            bool linked = player is not null;
            SubmitMatchButton.IsEnabled = linked;
            UploadPanel.SetEnabled(linked);
            if (player is null)
            {
                ProfileText.Text = "Aucune fiche joueur n'est liée à ce compte.";
                ProfileStatusText.Text = "Contactez un modérateur pour rattacher votre fiche.";
                SubmissionsList.ItemsSource = null;
                return;
            }
            ProfileText.Text = $"{player.FullName} — {player.Position} · {player.Club} · {player.Level.Label()}";
            ProfileStatusText.Text = player.Status == ValidationStatus.Verified
                ? "Fiche confirmée par un modérateur"
                : $"Fiche : {player.Status.Label()}";

            var items = App.PlayerContent.GetMyVideos().Select(v => new SubmissionItem("\uE714", v.Title,
                    $"Vidéo · {(v.IsLink ? v.Source : Path.GetFileName(v.Source))} · {v.AddedAt.ToLocalTime().ToString("d MMM yyyy", Fr)}",
                    v.Status.Label(), v.AddedAt))
                .Concat(App.PlayerContent.GetMySubmittedMatches().Select(m => new SubmissionItem("\uE7FC",
                    $"{m.HomeTeam} {m.HomeScore} - {m.AwayScore} {m.AwayTeam}",
                    $"Match · {m.CompetitionLabel} · {m.PlayedOn.ToString("d MMM yyyy", Fr)} · {m.MinutesPlayed} min, {m.Goals} but(s), {m.Assists} passe(s) D"
                        + (string.IsNullOrWhiteSpace(m.ReviewComment) ? string.Empty : $" · Modérateur : {m.ReviewComment}"),
                    m.Status.Label(), m.CreatedAt)))
                .OrderByDescending(i => i.Date)
                .ToArray();
            SubmissionsList.ItemsSource = items;
            EmptyText.Visibility = items.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        catch (Exception ex) { Show(InfoBarSeverity.Error, ex.Message); }
    }

    private void OnSubmitMatchClick(object sender, RoutedEventArgs e)
    {
        if (MatchDatePicker.Date is not DateTimeOffset date)
        {
            Show(InfoBarSeverity.Warning, "Choisissez la date du match.");
            return;
        }
        try
        {
            App.PlayerContent.SubmitMatch(new SubmittedMatch
            {
                CompetitionLabel = CompetitionBox.Text,
                HomeTeam = HomeTeamBox.Text,
                AwayTeam = AwayTeamBox.Text,
                HomeScore = Int(HomeScoreBox),
                AwayScore = Int(AwayScoreBox),
                PlayedOn = DateOnly.FromDateTime(date.Date),
                MinutesPlayed = Int(MinutesBox),
                Goals = Int(GoalsBox),
                Assists = Int(AssistsBox),
                Notes = MatchNotesBox.Text
            });
            HomeTeamBox.Text = AwayTeamBox.Text = MatchNotesBox.Text = string.Empty;
            HomeScoreBox.Value = AwayScoreBox.Value = GoalsBox.Value = AssistsBox.Value = 0;
            Load();
            Show(InfoBarSeverity.Success, "Match envoyé : un modérateur va confirmer les données.");
        }
        catch (Exception ex) { Show(InfoBarSeverity.Warning, ex.Message); }
    }

    private static int Int(NumberBox box) => double.IsNaN(box.Value) ? 0 : (int)Math.Round(box.Value);

    private void Show(InfoBarSeverity severity, string message)
    {
        MessageBar.Severity = severity;
        MessageBar.Message = message;
        MessageBar.IsOpen = true;
    }
}
