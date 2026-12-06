using Carreer_manager.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Filtres de recherche des matchs. Les critères null ou vides sont ignorés ;
/// les critères renseignés sont combinés avec AND.
/// </summary>
public sealed class MatchSearchCriteria
{
    public Guid? CompetitionId { get; set; }

    public string? Season { get; set; }

    /// <summary>Club présent à domicile ou à l'extérieur.</summary>
    public Guid? ClubId { get; set; }

    /// <summary>Nom d'équipe (recherche partielle, domicile ou extérieur).</summary>
    public string? TeamName { get; set; }

    /// <summary>Borne incluse.</summary>
    public DateTimeOffset? From { get; set; }

    /// <summary>Borne exclue.</summary>
    public DateTimeOffset? To { get; set; }

    public MatchStatus? Status { get; set; }
}
