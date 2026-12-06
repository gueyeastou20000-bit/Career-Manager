namespace Carreer_manager.Contracts.DTOs;

public sealed record LeagueDto(
    Guid Id,
    string Name,
    string Country,
    int Tier,
    string? LogoPath = null,
    DateTimeOffset? LogoUpdatedAt = null,
    int ClubsCount = 0,
    int CompetitionsCount = 0
);

public sealed record SaveLeagueRequest(
    string Name,
    string Country,
    int Tier = 1,
    string? LogoPath = null
);
