namespace Carreer_manager.Models;

/// <summary>
/// Vue en lecture seule d'une compétition (table Competitions : une ligue pour une saison),
/// limitée à ce dont le module matchs a besoin pour l'affichage et les filtres.
/// Le logo est celui de la ligue de la compétition.
/// </summary>
public sealed record CompetitionReference(
    Guid Id,
    string Name,
    string Country,
    string? LogoPath,
    string Season = "")
{
    /// <summary>Libellé des listes : « Premier League 2026/2027 ».</summary>
    public string DisplayName => string.IsNullOrWhiteSpace(Season) ? Name : $"{Name} {Season}";
}

/// <summary>
/// Vue en lecture seule d'un club (table Clubs, module clubs).
/// </summary>
public sealed record ClubReference(
    Guid Id,
    Guid? LeagueId,
    string Name,
    string? LogoPath);
