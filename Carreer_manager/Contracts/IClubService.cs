using Carreer_manager.Contracts.DTOs;

namespace Carreer_manager.Contracts;

public interface IClubService
{
    Task<IReadOnlyList<ClubDto>> GetAllAsync(CancellationToken ct = default);
    Task<ClubDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<ClubDto>> GetByLeagueAsync(Guid leagueId, CancellationToken ct = default);
    Task<IReadOnlyList<ClubDto>> SearchAsync(string? query, Guid? leagueId = null, CancellationToken ct = default);
    Task<OperationResult<ClubDto>> CreateAsync(SaveClubRequest request, CancellationToken ct = default);
    Task<OperationResult<ClubDto>> UpdateAsync(Guid id, SaveClubRequest request, CancellationToken ct = default);
    Task<OperationResult> DeleteAsync(Guid id, CancellationToken ct = default);
}
