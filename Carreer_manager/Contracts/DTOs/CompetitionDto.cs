using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Contracts.DTOs;

public sealed record CompetitionDto(
    Guid Id,
    Guid? LeagueId,
    string? LeagueName,
    string Name,
    string Season,
    CompetitionType Type,
    string Country,
    DateOnly? StartDate,
    DateOnly? EndDate,
    bool IsActive,
    string? LogoPath = null,
    int ParticipatingClubsCount = 0
);

public sealed record SaveCompetitionRequest(
    string Name,
    string Season,
    CompetitionType Type,
    string Country,
    Guid? LeagueId = null,
    DateOnly? StartDate = null,
    DateOnly? EndDate = null,
    bool IsActive = true,
    string? LogoPath = null
);
