using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Contracts;

/// <summary>
/// Gestion du profil utilisateur et administration des comptes, rôles et rattachements clubs.
/// </summary>
public interface IAccountService
{
    Task<UserDto?> GetByIdAsync(Guid userId, CancellationToken ct = default);
    Task<IReadOnlyList<UserDto>> GetAllUsersAsync(CancellationToken ct = default);
    Task<OperationResult<UserDto>> UpdateProfileAsync(Guid userId, string fullName, string? photoPath = null, CancellationToken ct = default);
    Task<OperationResult<UserDto>> UpdateAccountStatusAsync(Guid targetUserId, AccountStatus newStatus, CancellationToken ct = default);
    Task<OperationResult<UserDto>> AssignRoleAsync(Guid targetUserId, UserRole newRole, CancellationToken ct = default);
    Task<OperationResult> SetPrimaryOrganizationAsync(Guid targetUserId, Guid? clubId, CancellationToken ct = default);
    Task<OperationResult> AssignClubMembershipAsync(Guid targetUserId, Guid clubId, bool isPrimary = false, CancellationToken ct = default);
    Task<OperationResult> RemoveClubMembershipAsync(Guid targetUserId, Guid clubId, CancellationToken ct = default);
    Task<IReadOnlyList<ClubDto>> GetUserClubsAsync(Guid userId, CancellationToken ct = default);
}
