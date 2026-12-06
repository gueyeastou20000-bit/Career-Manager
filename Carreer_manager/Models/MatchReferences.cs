namespace Carreer_manager.Models;

/// <summary>
/// Vue en lecture seule d'une compétition (table Leagues, module championnats),
/// limitée à ce dont le module matchs a besoin pour l'affichage et les filtres.
/// </summary>
public sealed record CompetitionReference(
    Guid Id,
    string Name,
    string Country,
    string? LogoPath);

/// <summary>
/// Vue en lecture seule d'un club (table Clubs, module clubs).
/// </summary>
public sealed record ClubReference(
    Guid Id,
    Guid? LeagueId,
    string Name,
    string? LogoPath);
