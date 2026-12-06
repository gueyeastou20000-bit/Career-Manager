namespace Carreer_manager.Contracts.DTOs;

public sealed record ClubDto(
    Guid Id,
    Guid? LeagueId,
    string? LeagueName,
    string Name,
    string Country,
    string City,
    string? LogoPath = null,
    DateTimeOffset? LogoUpdatedAt = null
);

public sealed record SaveClubRequest(
    string Name,
    string Country,
    string City,
    Guid? LeagueId = null,
    string? LogoPath = null
);
