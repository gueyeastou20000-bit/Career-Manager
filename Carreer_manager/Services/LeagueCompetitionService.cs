using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services;

public sealed class LeagueCompetitionService : ILeagueCompetitionService
{
    public const string ErrEmptyFields = "EMPTY_FIELDS";
    public const string ErrInvalidTier = "INVALID_TIER";
    public const string ErrInvalidDates = "INVALID_DATES";
    public const string ErrLeagueNotFound = "LEAGUE_NOT_FOUND";
    public const string ErrCompetitionNotFound = "COMPETITION_NOT_FOUND";
    public const string ErrClubNotFound = "CLUB_NOT_FOUND";

    private readonly LeagueRepository _leagues;
    private readonly CompetitionRepository _competitions;
    private readonly ClubRepository _clubs;

    public LeagueCompetitionService(
        LeagueRepository leagues,
        CompetitionRepository competitions,
        ClubRepository clubs)
    {
        _leagues = leagues;
        _competitions = competitions;
        _clubs = clubs;
    }

    public async Task<IReadOnlyList<LeagueDto>> GetLeaguesAsync(string? query = null, CancellationToken ct = default)
    {
        var rows = await _leagues.GetAllAsync(ct);
        IEnumerable<(League League, int ClubsCount, int CompetitionsCount)> filtered = rows;

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            filtered = filtered.Where(x =>
                x.League.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.League.Country.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        return filtered.Select(ToLeagueDto).ToArray();
    }

    public async Task<LeagueDto?> GetLeagueByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _leagues.FindByIdAsync(id, ct);
        return row is null ? null : ToLeagueDto(row.Value);
    }

    public async Task<OperationResult<LeagueDto>> CreateLeagueAsync(SaveLeagueRequest request, CancellationToken ct = default)
    {
        var error = ValidateLeague(request);
        if (error is not null)
            return OperationResult<LeagueDto>.Fail(error.Value.Code, error.Value.Message);

        var league = new League
        {
            Id = Guid.NewGuid(),
            Name = request.Name.Trim(),
            Country = request.Country.Trim(),
            Tier = request.Tier,
            LogoPath = string.IsNullOrWhiteSpace(request.LogoPath) ? null : request.LogoPath.Trim(),
            LogoUpdatedAt = string.IsNullOrWhiteSpace(request.LogoPath) ? null : DateTimeOffset.UtcNow
        };

        await _leagues.AddAsync(league, ct);
        var created = await _leagues.FindByIdAsync(league.Id, ct);
        return OperationResult<LeagueDto>.Ok(ToLeagueDto(created!.Value), "Ligue créée avec succès.");
    }

    public async Task<OperationResult<LeagueDto>> UpdateLeagueAsync(Guid id, SaveLeagueRequest request, CancellationToken ct = default)
    {
        var existing = await _leagues.FindByIdAsync(id, ct);
        if (existing is null)
            return OperationResult<LeagueDto>.Fail(ErrLeagueNotFound, "Ligue introuvable.");

        var error = ValidateLeague(request);
        if (error is not null)
            return OperationResult<LeagueDto>.Fail(error.Value.Code, error.Value.Message);

        var league = existing.Value.League;
        league.Name = request.Name.Trim();
        league.Country = request.Country.Trim();
        league.Tier = request.Tier;
        league.LogoPath = string.IsNullOrWhiteSpace(request.LogoPath) ? null : request.LogoPath.Trim();
        league.LogoUpdatedAt = DateTimeOffset.UtcNow;

        await _leagues.UpdateAsync(league, ct);
        var updated = await _leagues.FindByIdAsync(id, ct);
        return OperationResult<LeagueDto>.Ok(ToLeagueDto(updated!.Value), "Ligue mise à jour.");
    }

    public async Task<OperationResult> DeleteLeagueAsync(Guid id, CancellationToken ct = default)
    {
        bool deleted = await _leagues.DeleteAsync(id, ct);
        return deleted
            ? OperationResult.Ok("Ligue supprimée.")
            : OperationResult.Fail(ErrLeagueNotFound, "Ligue introuvable.");
    }

    public async Task<IReadOnlyList<CompetitionDto>> GetCompetitionsAsync(
        string? query = null,
        Guid? leagueId = null,
        CompetitionType? type = null,
        CancellationToken ct = default)
    {
        var rows = await _competitions.GetAllAsync(ct);
        IEnumerable<(Competition Competition, string? LeagueName, int ParticipatingClubsCount)> filtered = rows;

        if (leagueId.HasValue)
            filtered = filtered.Where(x => x.Competition.LeagueId == leagueId.Value);

        if (type.HasValue)
            filtered = filtered.Where(x => x.Competition.Type == type.Value);

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            filtered = filtered.Where(x =>
                x.Competition.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Competition.Season.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Competition.Country.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (x.LeagueName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return filtered.Select(ToCompetitionDto).ToArray();
    }

    public async Task<CompetitionDto?> GetCompetitionByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _competitions.FindByIdAsync(id, ct);
        return row is null ? null : ToCompetitionDto(row.Value);
    }

    public async Task<IReadOnlyList<CompetitionDto>> GetCompetitionsForClubAsync(Guid clubId, CancellationToken ct = default)
    {
        var rows = await _competitions.GetForClubAsync(clubId, ct);
        return rows.Select(ToCompetitionDto).ToArray();
    }

    public async Task<OperationResult<CompetitionDto>> CreateCompetitionAsync(SaveCompetitionRequest request, CancellationToken ct = default)
    {
        var error = await ValidateCompetitionAsync(request, ct);
        if (error is not null)
            return OperationResult<CompetitionDto>.Fail(error.Value.Code, error.Value.Message);

        var cp = new Competition
        {
            Id = Guid.NewGuid(),
            LeagueId = request.LeagueId,
            Name = request.Name.Trim(),
            Season = request.Season.Trim(),
            Type = request.Type,
            Country = request.Country.Trim(),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            IsActive = request.IsActive,
            LogoPath = string.IsNullOrWhiteSpace(request.LogoPath) ? null : request.LogoPath.Trim(),
            LogoUpdatedAt = string.IsNullOrWhiteSpace(request.LogoPath) ? null : DateTimeOffset.UtcNow
        };

        await _competitions.AddAsync(cp, ct);
        var created = await _competitions.FindByIdAsync(cp.Id, ct);
        return OperationResult<CompetitionDto>.Ok(ToCompetitionDto(created!.Value), "Compétition créée avec succès.");
    }

    public async Task<OperationResult<CompetitionDto>> UpdateCompetitionAsync(Guid id, SaveCompetitionRequest request, CancellationToken ct = default)
    {
        var existing = await _competitions.FindByIdAsync(id, ct);
        if (existing is null)
            return OperationResult<CompetitionDto>.Fail(ErrCompetitionNotFound, "Compétition introuvable.");

        var error = await ValidateCompetitionAsync(request, ct);
        if (error is not null)
            return OperationResult<CompetitionDto>.Fail(error.Value.Code, error.Value.Message);

        var cp = existing.Value.Competition;
        cp.LeagueId = request.LeagueId;
        cp.Name = request.Name.Trim();
        cp.Season = request.Season.Trim();
        cp.Type = request.Type;
        cp.Country = request.Country.Trim();
        cp.StartDate = request.StartDate;
        cp.EndDate = request.EndDate;
        cp.IsActive = request.IsActive;
        cp.LogoPath = string.IsNullOrWhiteSpace(request.LogoPath) ? null : request.LogoPath.Trim();
        cp.LogoUpdatedAt = DateTimeOffset.UtcNow;

        await _competitions.UpdateAsync(cp, ct);
        var updated = await _competitions.FindByIdAsync(id, ct);
        return OperationResult<CompetitionDto>.Ok(ToCompetitionDto(updated!.Value), "Compétition mise à jour.");
    }

    public async Task<OperationResult> DeleteCompetitionAsync(Guid id, CancellationToken ct = default)
    {
        bool deleted = await _competitions.DeleteAsync(id, ct);
        return deleted
            ? OperationResult.Ok("Compétition supprimée.")
            : OperationResult.Fail(ErrCompetitionNotFound, "Compétition introuvable.");
    }

    public async Task<OperationResult> AssignClubToCompetitionAsync(Guid competitionId, Guid clubId, CancellationToken ct = default)
    {
        if (await _competitions.FindByIdAsync(competitionId, ct) is null)
            return OperationResult.Fail(ErrCompetitionNotFound, "Compétition introuvable.");

        if (await _clubs.FindByIdAsync(clubId, ct) is null)
            return OperationResult.Fail(ErrClubNotFound, "Club introuvable.");

        await _competitions.AssignClubAsync(competitionId, clubId, ct);
        return OperationResult.Ok("Club inscrit à la compétition.");
    }

    public async Task<OperationResult> RemoveClubFromCompetitionAsync(Guid competitionId, Guid clubId, CancellationToken ct = default)
    {
        if (await _competitions.FindByIdAsync(competitionId, ct) is null)
            return OperationResult.Fail(ErrCompetitionNotFound, "Compétition introuvable.");

        await _competitions.RemoveClubAsync(competitionId, clubId, ct);
        return OperationResult.Ok("Club retiré de la compétition.");
    }

    public async Task<IReadOnlyList<ClubDto>> GetClubsInCompetitionAsync(Guid competitionId, CancellationToken ct = default)
    {
        var rows = await _competitions.GetClubsInCompetitionAsync(competitionId, ct);
        return rows.Select(x => new ClubDto(
            x.Club.Id,
            x.Club.LeagueId,
            x.LeagueName,
            x.Club.Name,
            x.Club.Country,
            x.Club.City,
            x.Club.LogoPath,
            x.Club.LogoUpdatedAt)).ToArray();
    }

    private static (string Code, string Message)? ValidateLeague(SaveLeagueRequest request)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Name) || string.IsNullOrWhiteSpace(request.Country))
            return (ErrEmptyFields, "Le nom et le pays de la ligue sont obligatoires.");

        if (request.Tier is < 1 or > 10)
            return (ErrInvalidTier, "La division (Tier) doit être comprise entre 1 et 10.");

        return null;
    }

    private async Task<(string Code, string Message)?> ValidateCompetitionAsync(SaveCompetitionRequest request, CancellationToken ct)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Season) ||
            string.IsNullOrWhiteSpace(request.Country))
        {
            return (ErrEmptyFields, "Le nom, la saison et le pays de la compétition sont obligatoires.");
        }

        if (request.StartDate.HasValue && request.EndDate.HasValue && request.EndDate < request.StartDate)
            return (ErrInvalidDates, "La date de fin doit être postérieure ou égale à la date de début.");

        if (request.LeagueId.HasValue && await _leagues.FindByIdAsync(request.LeagueId.Value, ct) is null)
            return (ErrLeagueNotFound, "La ligue associée est introuvable.");

        return null;
    }

    private static LeagueDto ToLeagueDto((League League, int ClubsCount, int CompetitionsCount) row) => new(
        row.League.Id,
        row.League.Name,
        row.League.Country,
        row.League.Tier,
        row.League.LogoPath,
        row.League.LogoUpdatedAt,
        row.ClubsCount,
        row.CompetitionsCount);

    private static CompetitionDto ToCompetitionDto((Competition Competition, string? LeagueName, int ParticipatingClubsCount) row) => new(
        row.Competition.Id,
        row.Competition.LeagueId,
        row.LeagueName,
        row.Competition.Name,
        row.Competition.Season,
        row.Competition.Type,
        row.Competition.Country,
        row.Competition.StartDate,
        row.Competition.EndDate,
        row.Competition.IsActive,
        row.Competition.LogoPath,
        row.ParticipatingClubsCount);
}
