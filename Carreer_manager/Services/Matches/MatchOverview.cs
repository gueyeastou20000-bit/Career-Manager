using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Match enrichi des noms et logos de la compétition et des clubs, prêt à afficher.
/// </summary>
public sealed record MatchOverview(
    Match Match,
    CompetitionReference? Competition,
    ClubReference? HomeClub,
    ClubReference? AwayClub)
{
    public string CompetitionName => Competition?.Name ?? "Compétition inconnue";

    public string HomeName => TeamLabel(HomeClub?.Name, Match.HomeTeamName);

    public string AwayName => TeamLabel(AwayClub?.Name, Match.AwayTeamName);

    public string? HomeLogoPath => HomeClub?.LogoPath;

    public string? AwayLogoPath => AwayClub?.LogoPath;

    public string ScoreLabel =>
        Match.HomeScore.HasValue && Match.AwayScore.HasValue
            ? $"{Match.HomeScore} - {Match.AwayScore}"
            : "vs";

    public string StatusLabel => MatchLabels.Status(Match.Status);

    public string DateLabel =>
        Match.KickoffAt.ToLocalTime().ToString("ddd dd MMM yyyy · HH:mm");

    public string GetTeamName(TeamSide side) => side == TeamSide.Home ? HomeName : AwayName;

    private static string TeamLabel(string? clubName, string teamName)
    {
        string club = string.IsNullOrWhiteSpace(clubName) ? "Club inconnu" : clubName;
        return string.IsNullOrWhiteSpace(teamName) || teamName.Equals("Équipe première", StringComparison.OrdinalIgnoreCase)
            ? club
            : $"{club} ({teamName})";
    }
}
