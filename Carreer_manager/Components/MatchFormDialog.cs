using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using static Carreer_manager.Components.MatchUi;

namespace Carreer_manager.Components;

/// <summary>
/// Formulaire de création ou de modification d'un match (construit en code).
/// Les règles de <see cref="MatchRules"/> sont vérifiées avant de fermer la boîte.
/// </summary>
public static class MatchFormDialog
{
    public static async Task<Match?> ShowAsync(
        XamlRoot root,
        IReadOnlyList<CompetitionReference> competitions,
        IReadOnlyList<ClubReference> clubs,
        Match? existing = null)
    {
        bool isNew = existing is null;
        var match = existing is null ? new Match { Season = DefaultSeason() } : Clone(existing);

        var competition = new ComboBox { ItemsSource = competitions, DisplayMemberPath = nameof(CompetitionReference.DisplayName), PlaceholderText = "Choisir" };
        competition.SelectedItem = competitions.FirstOrDefault(c => c.Id == match.CompetitionId);
        var season = new TextBox { Text = match.Season, PlaceholderText = "2025/2026" };
        // Une compétition correspond à une saison : la saison suit la compétition choisie.
        competition.SelectionChanged += (_, _) =>
        {
            if (competition.SelectedItem is CompetitionReference { Season.Length: > 0 } selected)
                season.Text = selected.Season;
        };
        var round = new TextBox { Text = match.Round, PlaceholderText = "Journée 1" };
        var stadium = new TextBox { Text = match.Stadium };
        var homeClub = new ComboBox { ItemsSource = clubs, DisplayMemberPath = nameof(ClubReference.Name), PlaceholderText = "Club domicile" };
        homeClub.SelectedItem = clubs.FirstOrDefault(c => c.Id == match.HomeClubId);
        var awayClub = new ComboBox { ItemsSource = clubs, DisplayMemberPath = nameof(ClubReference.Name), PlaceholderText = "Club extérieur" };
        awayClub.SelectedItem = clubs.FirstOrDefault(c => c.Id == match.AwayClubId);
        var homeTeam = new TextBox { Text = isNew ? "Équipe première" : match.HomeTeamName };
        var awayTeam = new TextBox { Text = isNew ? "Équipe première" : match.AwayTeamName };
        var kickoff = match.KickoffAt == default ? DateTimeOffset.Now.Date.AddHours(15) : match.KickoffAt.ToLocalTime();
        var date = new CalendarDatePicker { Date = kickoff.Date };
        var time = new TimePicker { Time = kickoff.TimeOfDay, ClockIdentifier = "24HourClock", MinuteIncrement = 5 };
        var homeFormation = new TextBox { Text = match.HomeFormation, PlaceholderText = "4-3-3" };
        var awayFormation = new TextBox { Text = match.AwayFormation, PlaceholderText = "4-4-2" };
        var notes = new TextBox { Text = match.Notes, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 60 };

        // À la création, un match passé peut être saisi directement comme terminé avec son score.
        var status = new ComboBox
        {
            ItemsSource = new[] { MatchStatus.Scheduled, MatchStatus.Finished }.Select(MatchLabels.Status).ToList(),
            SelectedIndex = 0,
            IsEnabled = isNew
        };
        var homeScore = IntBox(match.HomeScore, 0, 99);
        var awayScore = IntBox(match.AwayScore, 0, 99);
        var errors = ErrorText();

        var content = new StackPanel { Spacing = 12, MinWidth = 520 };
        content.Children.Add(TwoColumns(
            Field("Compétition", competition), Field("Saison", season),
            Field("Journée / phase", round), Field("Stade", stadium),
            Field("Club domicile", homeClub), Field("Club extérieur", awayClub),
            Field("Équipe domicile", homeTeam), Field("Équipe extérieure", awayTeam),
            Field("Date", date), Field("Heure du coup d'envoi", time),
            Field("Formation domicile", homeFormation), Field("Formation extérieure", awayFormation)));
        if (isNew)
        {
            content.Children.Add(TwoColumns(
                Field("État initial", status), new Border(),
                Field("Score domicile (si terminé)", homeScore), Field("Score extérieur (si terminé)", awayScore)));
        }
        content.Children.Add(Field("Notes", notes));
        content.Children.Add(errors);

        var dialog = Dialog(root, isNew ? "Nouveau match" : "Modifier le match", content);

        dialog.PrimaryButtonClick += (_, args) =>
        {
            match.CompetitionId = (competition.SelectedItem as CompetitionReference)?.Id ?? Guid.Empty;
            match.Season = season.Text;
            match.Round = round.Text;
            match.Stadium = stadium.Text;
            match.HomeClubId = (homeClub.SelectedItem as ClubReference)?.Id ?? Guid.Empty;
            match.AwayClubId = (awayClub.SelectedItem as ClubReference)?.Id ?? Guid.Empty;
            match.HomeTeamName = homeTeam.Text;
            match.AwayTeamName = awayTeam.Text;
            match.HomeFormation = homeFormation.Text.Trim();
            match.AwayFormation = awayFormation.Text.Trim();
            match.Notes = notes.Text;

            var day = date.Date ?? DateTimeOffset.Now;
            var local = new DateTime(day.Year, day.Month, day.Day).Add(time.Time);
            match.KickoffAt = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));

            if (isNew)
            {
                match.Status = status.SelectedIndex == 1 ? MatchStatus.Finished : MatchStatus.Scheduled;
                match.HomeScore = match.Status == MatchStatus.Finished ? ReadInt(homeScore) : null;
                match.AwayScore = match.Status == MatchStatus.Finished ? ReadInt(awayScore) : null;
            }

            var problems = MatchRules.Validate(match);
            if (problems.Count > 0)
            {
                ShowErrors(errors, problems);
                args.Cancel = true;
            }
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary ? match : null;
    }

    private static string DefaultSeason()
    {
        var today = DateTime.Today;
        int start = today.Month >= 7 ? today.Year : today.Year - 1;
        return $"{start}/{start + 1}";
    }

    private static Match Clone(Match m) => new()
    {
        Id = m.Id, CompetitionId = m.CompetitionId, Season = m.Season, Round = m.Round,
        HomeClubId = m.HomeClubId, AwayClubId = m.AwayClubId, HomeTeamName = m.HomeTeamName,
        AwayTeamName = m.AwayTeamName, KickoffAt = m.KickoffAt, Stadium = m.Stadium,
        Status = m.Status, HomeScore = m.HomeScore, AwayScore = m.AwayScore,
        HomeFormation = m.HomeFormation, AwayFormation = m.AwayFormation, Notes = m.Notes,
        CreatedAt = m.CreatedAt, UpdatedAt = m.UpdatedAt
    };
}
