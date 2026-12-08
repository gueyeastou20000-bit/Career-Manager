using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Gestion des matchs : création, modification, cycle de vie, consultation.
/// </summary>
public sealed class MatchService : IMatchService
{
    private readonly IMatchRepository _matches;
    private readonly IMatchReferenceDataReader _references;
    private readonly IPlayerMatchRatingRepository _ratings;

    public MatchService(
        IMatchRepository matches,
        IMatchReferenceDataReader references,
        IPlayerMatchRatingRepository ratings)
    {
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _references = references ?? throw new ArgumentNullException(nameof(references));
        _ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
    }

    public IReadOnlyList<MatchOverview> Search(MatchSearchCriteria criteria)
    {
        var competitions = _references.GetCompetitions().ToDictionary(c => c.Id);
        var clubs = _references.GetClubs().ToDictionary(c => c.Id);

        return _matches.Search(criteria)
            .Select(m => new MatchOverview(
                m,
                competitions.GetValueOrDefault(m.CompetitionId),
                clubs.GetValueOrDefault(m.HomeClubId),
                clubs.GetValueOrDefault(m.AwayClubId)))
            .ToList();
    }

    public MatchOverview? GetOverview(Guid matchId)
    {
        var match = _matches.GetById(matchId);
        return match is null ? null : BuildOverview(match);
    }

    public Match? GetById(Guid matchId) => _matches.GetById(matchId);

    public IReadOnlyList<CompetitionReference> GetCompetitions() => _references.GetCompetitions();

    public IReadOnlyList<ClubReference> GetClubs() => _references.GetClubs();

    public IReadOnlyList<string> GetSeasons() => _matches.GetSeasons();

    public Match Create(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        Normalize(match);
        match.CreatedAt = match.UpdatedAt = DateTimeOffset.UtcNow;

        var errors = MatchRules.Validate(match);
        ValidateReferences(match, errors);
        MatchValidationException.ThrowIfAny(errors);

        _matches.Add(match);
        return match;
    }

    public void Update(Match match)
    {
        ArgumentNullException.ThrowIfNull(match);
        var existing = _matches.GetById(match.Id)
            ?? throw new KeyNotFoundException("Match introuvable.");

        Normalize(match);
        var errors = MatchRules.Validate(match);
        ValidateReferences(match, errors);
        if (!MatchRules.CanTransition(existing.Status, match.Status))
            errors.Add($"Passage de « {MatchLabels.Status(existing.Status)} » à « {MatchLabels.Status(match.Status)} » non autorisé.");
        MatchValidationException.ThrowIfAny(errors);

        match.CreatedAt = existing.CreatedAt;
        match.UpdatedAt = DateTimeOffset.UtcNow;
        _matches.Update(match);
    }

    public void ChangeStatus(Guid matchId, MatchStatus status, int? homeScore = null, int? awayScore = null)
    {
        var match = _matches.GetById(matchId)
            ?? throw new KeyNotFoundException("Match introuvable.");

        if (!MatchRules.CanTransition(match.Status, status))
            throw new MatchValidationException(
                $"Passage de « {MatchLabels.Status(match.Status)} » à « {MatchLabels.Status(status)} » non autorisé.");

        if (status is MatchStatus.Live or MatchStatus.Finished)
        {
            match.HomeScore = homeScore ?? match.HomeScore ?? 0;
            match.AwayScore = awayScore ?? match.AwayScore ?? 0;
        }
        else
        {
            match.HomeScore = null;
            match.AwayScore = null;
        }

        match.Status = status;
        MatchValidationException.ThrowIfAny(MatchRules.Validate(match));
        match.UpdatedAt = DateTimeOffset.UtcNow;
        _matches.Update(match);
    }

    public void Delete(Guid matchId)
    {
        if (_ratings.GetByMatchId(matchId).Count > 0)
            throw new MatchValidationException(
                "Ce match possède des évaluations : il ne peut pas être supprimé afin de conserver l'historique.");

        if (!_matches.Delete(matchId))
            throw new KeyNotFoundException("Match introuvable.");
    }

    private MatchOverview BuildOverview(Match match) => new(
        match,
        _references.GetCompetition(match.CompetitionId),
        _references.GetClub(match.HomeClubId),
        _references.GetClub(match.AwayClubId));

    private void ValidateReferences(Match match, List<string> errors)
    {
        if (match.CompetitionId != Guid.Empty)
        {
            var competition = _references.GetCompetition(match.CompetitionId);
            if (competition is null)
                errors.Add("La compétition sélectionnée n'existe pas.");
            else if (!string.IsNullOrWhiteSpace(competition.Season) && match.Season != competition.Season)
                errors.Add($"La saison doit être celle de la compétition ({competition.Season}).");
        }
        if (match.HomeClubId != Guid.Empty && _references.GetClub(match.HomeClubId) is null)
            errors.Add("Le club domicile n'existe pas.");
        if (match.AwayClubId != Guid.Empty && _references.GetClub(match.AwayClubId) is null)
            errors.Add("Le club extérieur n'existe pas.");
    }

    private static void Normalize(Match match)
    {
        match.Season = match.Season?.Trim() ?? string.Empty;
        match.Round = match.Round?.Trim() ?? string.Empty;
        match.HomeTeamName = match.HomeTeamName?.Trim() ?? string.Empty;
        match.AwayTeamName = match.AwayTeamName?.Trim() ?? string.Empty;
        match.Stadium = match.Stadium?.Trim() ?? string.Empty;
        match.HomeFormation = match.HomeFormation?.Trim() ?? string.Empty;
        match.AwayFormation = match.AwayFormation?.Trim() ?? string.Empty;
        match.Notes = match.Notes?.Trim() ?? string.Empty;
    }
}
