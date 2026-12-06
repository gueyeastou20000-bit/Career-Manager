using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Models;

namespace Carreer_manager.Services;

public sealed class ClubService : IClubService
{
    public const string ErrEmptyFields = "EMPTY_FIELDS";
    public const string ErrInvalidName = "INVALID_CLUB_NAME";
    public const string ErrLeagueNotFound = "LEAGUE_NOT_FOUND";
    public const string ErrClubNotFound = "CLUB_NOT_FOUND";

    private readonly ClubRepository _clubs;
    private readonly LeagueRepository _leagues;

    public ClubService(ClubRepository clubs, LeagueRepository leagues)
    {
        _clubs = clubs;
        _leagues = leagues;
    }

    public async Task<IReadOnlyList<ClubDto>> GetAllAsync(CancellationToken ct = default)
    {
        var rows = await _clubs.GetAllAsync(ct);
        return rows.Select(ToDto).ToArray();
    }

    public async Task<ClubDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var row = await _clubs.FindByIdAsync(id, ct);
        return row is null ? null : ToDto(row.Value);
    }

    public async Task<IReadOnlyList<ClubDto>> GetByLeagueAsync(Guid leagueId, CancellationToken ct = default)
    {
        var all = await _clubs.GetAllAsync(ct);
        return all.Where(x => x.Club.LeagueId == leagueId).Select(ToDto).ToArray();
    }

    public async Task<IReadOnlyList<ClubDto>> SearchAsync(string? query, Guid? leagueId = null, CancellationToken ct = default)
    {
        var all = await _clubs.GetAllAsync(ct);
        IEnumerable<(Club Club, string? LeagueName)> filtered = all;

        if (leagueId.HasValue)
        {
            filtered = filtered.Where(x => x.Club.LeagueId == leagueId.Value);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            filtered = filtered.Where(x =>
                x.Club.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Club.City.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                x.Club.Country.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (x.LeagueName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        return filtered.Select(ToDto).ToArray();
    }

    public async Task<OperationResult<ClubDto>> CreateAsync(SaveClubRequest request, CancellationToken ct = default)
    {
        var validation = await ValidateAsync(request, ct);
        if (validation is not null)
            return OperationResult<ClubDto>.Fail(validation.Value.Code, validation.Value.Message);

        var club = new Club
        {
            Id = Guid.NewGuid(),
            LeagueId = request.LeagueId,
            Name = request.Name.Trim(),
            Country = request.Country.Trim(),
            City = request.City.Trim(),
            LogoPath = string.IsNullOrWhiteSpace(request.LogoPath) ? null : request.LogoPath.Trim(),
            LogoUpdatedAt = string.IsNullOrWhiteSpace(request.LogoPath) ? null : DateTimeOffset.UtcNow
        };

        await _clubs.AddAsync(club, ct);
        var created = await _clubs.FindByIdAsync(club.Id, ct);
        return OperationResult<ClubDto>.Ok(ToDto(created!.Value), "Club créé avec succès.");
    }

    public async Task<OperationResult<ClubDto>> UpdateAsync(Guid id, SaveClubRequest request, CancellationToken ct = default)
    {
        var existing = await _clubs.FindByIdAsync(id, ct);
        if (existing is null)
            return OperationResult<ClubDto>.Fail(ErrClubNotFound, "Club introuvable.");

        var validation = await ValidateAsync(request, ct);
        if (validation is not null)
            return OperationResult<ClubDto>.Fail(validation.Value.Code, validation.Value.Message);

        var club = existing.Value.Club;
        club.LeagueId = request.LeagueId;
        club.Name = request.Name.Trim();
        club.Country = request.Country.Trim();
        club.City = request.City.Trim();
        club.LogoPath = string.IsNullOrWhiteSpace(request.LogoPath) ? null : request.LogoPath.Trim();
        club.LogoUpdatedAt = DateTimeOffset.UtcNow;

        await _clubs.UpdateAsync(club, ct);
        var updated = await _clubs.FindByIdAsync(id, ct);
        return OperationResult<ClubDto>.Ok(ToDto(updated!.Value), "Club mis à jour.");
    }

    public async Task<OperationResult> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        bool deleted = await _clubs.DeleteAsync(id, ct);
        return deleted
            ? OperationResult.Ok("Club supprimé.")
            : OperationResult.Fail(ErrClubNotFound, "Club introuvable.");
    }

    private async Task<(string Code, string Message)?> ValidateAsync(SaveClubRequest request, CancellationToken ct)
    {
        if (request is null ||
            string.IsNullOrWhiteSpace(request.Name) ||
            string.IsNullOrWhiteSpace(request.Country) ||
            string.IsNullOrWhiteSpace(request.City))
        {
            return (ErrEmptyFields, "Le nom, le pays et la ville du club sont obligatoires.");
        }

        var name = request.Name.Trim();
        if (name.Length < 2 || name.Length > 100)
        {
            return (ErrInvalidName, "Le nom du club doit contenir entre 2 et 100 caractères.");
        }

        if (request.LeagueId.HasValue && await _leagues.FindByIdAsync(request.LeagueId.Value, ct) is null)
        {
            return (ErrLeagueNotFound, "La ligue sélectionnée est introuvable.");
        }

        return null;
    }

    private static ClubDto ToDto((Club Club, string? LeagueName) row) => new(
        row.Club.Id,
        row.Club.LeagueId,
        row.LeagueName,
        row.Club.Name,
        row.Club.Country,
        row.Club.City,
        row.Club.LogoPath,
        row.Club.LogoUpdatedAt);
}
