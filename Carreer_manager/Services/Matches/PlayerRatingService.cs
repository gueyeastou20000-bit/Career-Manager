using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Évaluation subjective des joueurs par un analyste ou un scout.
/// </summary>
public sealed class PlayerRatingService : IPlayerRatingService
{
    /// <summary>Rôles autorisés à évaluer un joueur après un match.</summary>
    public static readonly IReadOnlyList<UserRole> EvaluatorRoles =
        new[] { UserRole.Scout, UserRole.VideoAnalyst, UserRole.Manager, UserRole.Admin, UserRole.SystemAdmin };

    private readonly IMatchRepository _matches;
    private readonly IMatchPerformanceRepository _performances;
    private readonly IPlayerMatchRatingRepository _ratings;
    private readonly IPlayerRepository _players;
    private readonly IMatchEvaluatorProvider _evaluators;
    private readonly RatingCalculator _calculator;

    public PlayerRatingService(
        IMatchRepository matches,
        IMatchPerformanceRepository performances,
        IPlayerMatchRatingRepository ratings,
        IPlayerRepository players,
        IMatchEvaluatorProvider evaluators,
        RatingCalculator? calculator = null)
    {
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _performances = performances ?? throw new ArgumentNullException(nameof(performances));
        _ratings = ratings ?? throw new ArgumentNullException(nameof(ratings));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _evaluators = evaluators ?? throw new ArgumentNullException(nameof(evaluators));
        _calculator = calculator ?? new RatingCalculator();
    }

    public string OverallMethodDescription => _calculator.Description;

    public MatchEvaluator? CurrentEvaluator => _evaluators.GetCurrentEvaluator();

    public double PreviewOverall(double technical, double tactical, double physical, double mental, double collective) =>
        _calculator.ComputeOverall(technical, tactical, physical, mental, collective);

    public PlayerMatchRating Rate(PlayerMatchRating draft) => Save(draft, previous: null);

    public PlayerMatchRating Revise(Guid previousRatingId, PlayerMatchRating draft)
    {
        var previous = _ratings.GetById(previousRatingId)
            ?? throw new KeyNotFoundException("Évaluation introuvable.");
        return Save(draft, previous);
    }

    public IReadOnlyList<PlayerRatingView> GetMatchRatings(Guid matchId) =>
        ToViews(_ratings.GetByMatchId(matchId));

    public IReadOnlyList<PlayerRatingSummary> GetMatchSummary(Guid matchId) =>
        GetMatchRatings(matchId)
            .Where(v => v.IsCurrent)
            .GroupBy(v => v.Rating.PlayerId)
            .Select(g => new PlayerRatingSummary(
                g.Key,
                g.First().PlayerName,
                g.Count(),
                Avg(g, r => r.Overall),
                Avg(g, r => r.Technical),
                Avg(g, r => r.Tactical),
                Avg(g, r => r.Physical),
                Avg(g, r => r.Mental),
                Avg(g, r => r.Collective)))
            .OrderByDescending(s => s.AverageOverall)
            .ToList();

    public IReadOnlyList<PlayerRatingView> GetPlayerHistory(Guid playerId) =>
        ToViews(_ratings.GetByPlayerId(playerId));

    private PlayerMatchRating Save(PlayerMatchRating draft, PlayerMatchRating? previous)
    {
        ArgumentNullException.ThrowIfNull(draft);

        var evaluator = _evaluators.GetCurrentEvaluator()
            ?? throw new MatchValidationException(
                "Aucun utilisateur authentifié : l'évaluation ne peut pas être enregistrée.");
        if (!EvaluatorRoles.Contains(evaluator.Role))
            throw new MatchValidationException(
                $"Le rôle « {MatchLabels.Role(evaluator.Role)} » n'est pas autorisé à évaluer un joueur.");

        // Les données d'auteur viennent uniquement de l'identité authentifiée.
        var rating = new PlayerMatchRating
        {
            Id = Guid.NewGuid(),
            MatchId = previous?.MatchId ?? draft.MatchId,
            PlayerId = previous?.PlayerId ?? draft.PlayerId,
            AuthorId = evaluator.UserId,
            AuthorRole = evaluator.Role,
            EvaluatedAt = DateTimeOffset.UtcNow,
            Technical = draft.Technical,
            Tactical = draft.Tactical,
            Physical = draft.Physical,
            Mental = draft.Mental,
            Collective = draft.Collective,
            Overall = draft.Overall,
            OverallMethod = draft.OverallMethod,
            Comment = draft.Comment?.Trim() ?? string.Empty,
            Observations = draft.Observations?.Trim() ?? string.Empty,
            SupersedesRatingId = previous?.Id
        };
        _calculator.Apply(rating);

        var errors = RatingCalculator.Validate(rating);
        var match = _matches.GetById(rating.MatchId);
        if (match is null)
            errors.Add("Le match n'existe pas.");
        else if (match.Status != MatchStatus.Finished)
            errors.Add("Un joueur ne peut être évalué qu'après la fin du match.");

        if (_players.GetById(rating.PlayerId) is null)
            errors.Add("Le joueur n'existe pas.");
        else if (_performances.GetByMatchAndPlayer(rating.MatchId, rating.PlayerId) is null)
            errors.Add("Le joueur doit figurer dans les statistiques du match pour être évalué.");

        if (previous is not null)
        {
            if (previous.AuthorId != evaluator.UserId)
                errors.Add("Seul l'auteur d'une évaluation peut la réviser.");
            if (_ratings.GetByMatchId(previous.MatchId).Any(r => r.SupersedesRatingId == previous.Id))
                errors.Add("Cette évaluation a déjà été révisée : révisez la version la plus récente.");
        }

        MatchValidationException.ThrowIfAny(errors);

        try
        {
            _ratings.Add(rating);
        }
        catch (SqliteException ex) when (ex.SqliteErrorCode == 19)
        {
            throw new MatchValidationException("L'auteur de l'évaluation est inconnu de la base de données.");
        }

        return rating;
    }

    private List<PlayerRatingView> ToViews(IReadOnlyList<PlayerMatchRating> ratings)
    {
        var superseded = ratings.Where(r => r.SupersedesRatingId.HasValue)
            .Select(r => r.SupersedesRatingId!.Value).ToHashSet();
        var names = new Dictionary<Guid, string>();
        return ratings.Select(r =>
        {
            if (!names.TryGetValue(r.PlayerId, out var name))
                names[r.PlayerId] = name = _players.GetById(r.PlayerId)?.FullName ?? "Joueur supprimé";
            return new PlayerRatingView(r, name, !superseded.Contains(r.Id));
        }).ToList();
    }

    private static double Avg(IEnumerable<PlayerRatingView> views, Func<PlayerMatchRating, double> selector) =>
        Math.Round(views.Average(v => selector(v.Rating)), 1);
}
