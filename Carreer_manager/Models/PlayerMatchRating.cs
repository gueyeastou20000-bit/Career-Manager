using Carreer_manager.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Évaluation subjective d'un joueur pour un match, par un analyste ou un scout.
/// Séparée des statistiques objectives (<see cref="MatchPerformance"/>).
/// Une évaluation n'est jamais modifiée : une révision crée une nouvelle ligne
/// qui référence la précédente via <see cref="SupersedesRatingId"/>.
/// </summary>
public sealed class PlayerMatchRating
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MatchId { get; set; }

    public Guid PlayerId { get; set; }

    /// <summary>Auteur de l'évaluation (table Users).</summary>
    public Guid AuthorId { get; set; }

    /// <summary>Rôle de l'auteur au moment de l'évaluation.</summary>
    public UserRole AuthorRole { get; set; }

    public DateTimeOffset EvaluatedAt { get; set; } = DateTimeOffset.UtcNow;

    /// <summary>Qualité technique (0 à 10).</summary>
    public double Technical { get; set; }

    /// <summary>Compréhension du jeu (0 à 10).</summary>
    public double Tactical { get; set; }

    /// <summary>Endurance et intensité (0 à 10).</summary>
    public double Physical { get; set; }

    /// <summary>Concentration et comportement (0 à 10).</summary>
    public double Mental { get; set; }

    /// <summary>Contribution à l'équipe (0 à 10).</summary>
    public double Collective { get; set; }

    /// <summary>Note générale du match (0 à 10).</summary>
    public double Overall { get; set; }

    public RatingMethod OverallMethod { get; set; } = RatingMethod.WeightedAverage;

    public string Comment { get; set; } = string.Empty;

    public string Observations { get; set; } = string.Empty;

    /// <summary>Évaluation précédente remplacée par celle-ci, le cas échéant.</summary>
    public Guid? SupersedesRatingId { get; set; }
}
