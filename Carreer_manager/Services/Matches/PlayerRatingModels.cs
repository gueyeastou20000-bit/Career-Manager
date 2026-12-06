using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Évaluation subjective enrichie pour l'affichage. Distincte des statistiques objectives.
/// </summary>
public sealed record PlayerRatingView(PlayerMatchRating Rating, string PlayerName, bool IsCurrent)
{
    public string AuthorLabel => $"{MatchLabels.Role(Rating.AuthorRole)} · {Rating.AuthorId.ToString("D")[..8]}";

    public string DateLabel => Rating.EvaluatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm");

    public string MethodLabel => Rating.OverallMethod == RatingMethod.Manual ? "Note globale saisie" : "Note globale calculée";

    public string StatusLabel => IsCurrent
        ? (Rating.SupersedesRatingId.HasValue ? "Révision" : "Actuelle")
        : "Remplacée";

    public string CriteriaLabel =>
        $"Tech. {Rating.Technical:0.0} · Tact. {Rating.Tactical:0.0} · Phys. {Rating.Physical:0.0} · " +
        $"Mental {Rating.Mental:0.0} · Coll. {Rating.Collective:0.0}";

    public string OverallLabel => Rating.Overall.ToString("0.0");
}

/// <summary>Synthèse des évaluations actuelles d'un joueur pour un match.</summary>
public sealed record PlayerRatingSummary(
    Guid PlayerId,
    string PlayerName,
    int EvaluationCount,
    double AverageOverall,
    double AverageTechnical,
    double AverageTactical,
    double AveragePhysical,
    double AverageMental,
    double AverageCollective)
{
    public string AverageLabel => AverageOverall.ToString("0.0");
}
