using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Contracts;

public interface ILeagueCompetitionService
{
    // Ligues
    Task<IReadOnlyList<LeagueDto>> GetLeaguesAsync(string? query = null, CancellationToken ct = default);
    Task<LeagueDto?> GetLeagueByIdAsync(Guid id, CancellationToken ct = default);
    Task<OperationResult<LeagueDto>> CreateLeagueAsync(SaveLeagueRequest request, CancellationToken ct = default);
    Task<OperationResult<LeagueDto>> UpdateLeagueAsync(Guid id, SaveLeagueRequest request, CancellationToken ct = default);
    Task<OperationResult> DeleteLeagueAsync(Guid id, CancellationToken ct = default);

    // Compétitions
    Task<IReadOnlyList<CompetitionDto>> GetCompetitionsAsync(string? query = null, Guid? leagueId = null, CompetitionType? type = null, CancellationToken ct = default);
    Task<CompetitionDto?> GetCompetitionByIdAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<CompetitionDto>> GetCompetitionsForClubAsync(Guid clubId, CancellationToken ct = default);
    Task<OperationResult<CompetitionDto>> CreateCompetitionAsync(SaveCompetitionRequest request, CancellationToken ct = default);
    Task<OperationResult<CompetitionDto>> UpdateCompetitionAsync(Guid id, SaveCompetitionRequest request, CancellationToken ct = default);
    Task<OperationResult> DeleteCompetitionAsync(Guid id, CancellationToken ct = default);

    // Participation clubs <-> compétitions
    Task<OperationResult> AssignClubToCompetitionAsync(Guid competitionId, Guid clubId, CancellationToken ct = default);
    Task<OperationResult> RemoveClubFromCompetitionAsync(Guid competitionId, Guid clubId, CancellationToken ct = default);
    Task<IReadOnlyList<ClubDto>> GetClubsInCompetitionAsync(Guid competitionId, CancellationToken ct = default);
}
