using System.Text.RegularExpressions;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Match = Carreer_manager.Models.Match;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Règles de cohérence d'un match, appliquées avant tout enregistrement.
/// </summary>
public static partial class MatchRules
{
    public const int MaxTextLength = 200;

    private static readonly IReadOnlyDictionary<MatchStatus, MatchStatus[]> AllowedTransitions =
        new Dictionary<MatchStatus, MatchStatus[]>
        {
            [MatchStatus.Scheduled] = new[] { MatchStatus.Live, MatchStatus.Finished, MatchStatus.Postponed, MatchStatus.Cancelled },
            [MatchStatus.Live] = new[] { MatchStatus.Finished, MatchStatus.Postponed, MatchStatus.Cancelled },
            [MatchStatus.Postponed] = new[] { MatchStatus.Scheduled, MatchStatus.Cancelled },
            [MatchStatus.Finished] = Array.Empty<MatchStatus>(),
            [MatchStatus.Cancelled] = Array.Empty<MatchStatus>()
        };

    [GeneratedRegex(@"^\d{4}(/\d{4})?$")]
    private static partial Regex SeasonRegex();

    [GeneratedRegex(@"^[1-9](-[1-9]){2,4}$")]
    private static partial Regex FormationRegex();

    /// <summary>Indique si le passage d'un statut à un autre est autorisé.</summary>
    public static bool CanTransition(MatchStatus from, MatchStatus to) =>
        from == to || AllowedTransitions[from].Contains(to);

    public static IReadOnlyList<MatchStatus> GetNextStatuses(MatchStatus from) =>
        AllowedTransitions[from];

    /// <summary>"2025/2026" (années consécutives) ou "2026".</summary>
    public static bool IsValidSeason(string? season)
    {
        if (string.IsNullOrWhiteSpace(season) || !SeasonRegex().IsMatch(season))
            return false;
        if (season.Length == 4)
            return true;
        return int.Parse(season[5..]) == int.Parse(season[..4]) + 1;
    }

    /// <summary>Vide ou au format "4-3-3", "4-2-3-1"… totalisant 10 joueurs de champ.</summary>
    public static bool IsValidFormation(string? formation)
    {
        if (string.IsNullOrWhiteSpace(formation))
            return true;
        if (!FormationRegex().IsMatch(formation))
            return false;
        return formation.Split('-').Sum(int.Parse) == 10;
    }

    public static List<string> Validate(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        var errors = new List<string>();

        if (match.Id == Guid.Empty) errors.Add("L'identifiant du match est invalide.");
        if (match.CompetitionId == Guid.Empty) errors.Add("La compétition est obligatoire.");
        if (match.HomeClubId == Guid.Empty || match.AwayClubId == Guid.Empty)
            errors.Add("Les deux équipes sont obligatoires.");
        else if (match.HomeClubId == match.AwayClubId)
            errors.Add("Les deux équipes doivent appartenir à des clubs différents.");

        if (!IsValidSeason(match.Season))
            errors.Add("La saison doit être au format AAAA/AAAA (années consécutives) ou AAAA.");
        if (match.KickoffAt == default)
            errors.Add("La date du match est obligatoire.");
        if (!Enum.IsDefined(match.Status))
            errors.Add("Le statut du match est inconnu.");
        if (!IsValidFormation(match.HomeFormation) || !IsValidFormation(match.AwayFormation))
            errors.Add("Une formation doit être au format 4-3-3 (10 joueurs de champ).");

        foreach (var (value, label) in new[]
        {
            (match.Round, "La journée"), (match.HomeTeamName, "Le nom d'équipe domicile"),
            (match.AwayTeamName, "Le nom d'équipe extérieur"), (match.Stadium, "Le stade")
        })
        {
            if (value.Length > MaxTextLength)
                errors.Add($"{label} dépasse {MaxTextLength} caractères.");
        }

        bool hasScore = match.HomeScore.HasValue || match.AwayScore.HasValue;
        bool fullScore = match.HomeScore.HasValue && match.AwayScore.HasValue;

        switch (match.Status)
        {
            case MatchStatus.Live:
            case MatchStatus.Finished:
                if (!fullScore)
                    errors.Add("Le score des deux équipes est obligatoire pour un match en cours ou terminé.");
                break;
            default:
                if (hasScore)
                    errors.Add("Un match programmé, reporté ou annulé ne peut pas avoir de score.");
                break;
        }

        if (match.HomeScore < 0 || match.AwayScore < 0)
            errors.Add("Un score ne peut pas être négatif.");

        return errors;
    }
}
