using Carreer_manager.Auth;
using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Services;

public sealed class AccountService : IAccountService
{
    public const string ErrUserNotFound = "USER_NOT_FOUND";
    public const string ErrInvalidFullName = "INVALID_FULL_NAME";
    public const string ErrClubNotFound = "CLUB_NOT_FOUND";
    public const string ErrLastSystemAdmin = "LAST_SYSTEM_ADMIN";

    private readonly UserRepository _users;
    private readonly ClubRepository _clubs;
    private readonly SessionRepository _sessions;

    public AccountService(UserRepository users, ClubRepository clubs, SessionRepository sessions)
    {
        _users = users;
        _clubs = clubs;
        _sessions = sessions;
    }

    public async Task<UserDto?> GetByIdAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _users.FindByIdAsync(userId, ct);
        return user is null ? null : AuthService.ToDto(user);
    }

    public async Task<IReadOnlyList<UserDto>> GetAllUsersAsync(CancellationToken ct = default)
    {
        var users = await _users.GetAllAsync(ct);
        return users.Select(AuthService.ToDto).ToArray();
    }

    public async Task<OperationResult<UserDto>> UpdateProfileAsync(
        Guid userId,
        string fullName,
        string? photoPath = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return OperationResult<UserDto>.Fail(ErrInvalidFullName, "Le nom complet est obligatoire.");

        var trimmed = fullName.Trim();
        if (trimmed.Length < 2 || trimmed.Length > 100)
            return OperationResult<UserDto>.Fail(ErrInvalidFullName, "Le nom complet doit contenir entre 2 et 100 caractères.");

        var user = await _users.FindByIdAsync(userId, ct);
        if (user is null)
            return OperationResult<UserDto>.Fail(ErrUserNotFound, "Compte utilisateur introuvable.");

        var cleanPhoto = string.IsNullOrWhiteSpace(photoPath) ? null : photoPath.Trim();
        await _users.UpdateProfileAsync(userId, trimmed, cleanPhoto, ct);

        var updated = await _users.FindByIdAsync(userId, ct);
        return OperationResult<UserDto>.Ok(AuthService.ToDto(updated!), "Profil mis à jour.");
    }

    public async Task<OperationResult<UserDto>> UpdateAccountStatusAsync(
        Guid targetUserId,
        AccountStatus newStatus,
        CancellationToken ct = default)
    {
        var target = await _users.FindByIdAsync(targetUserId, ct);
        if (target is null)
            return OperationResult<UserDto>.Fail(ErrUserNotFound, "Compte cible introuvable.");

        if (target.Role == UserRole.SystemAdmin && newStatus != AccountStatus.Active)
        {
            var allUsers = await _users.GetAllAsync(ct);
            int activeSysAdmins = allUsers.Count(u => u.Role == UserRole.SystemAdmin && u.Status == AccountStatus.Active);
            if (activeSysAdmins <= 1 && target.Status == AccountStatus.Active)
            {
                return OperationResult<UserDto>.Fail(ErrLastSystemAdmin, "Impossible de suspendre le dernier super-administrateur actif.");
            }
        }

        await _users.UpdateStatusAsync(targetUserId, newStatus, ct);
        if (newStatus != AccountStatus.Active)
        {
            await _sessions.RevokeAllForUserAsync(targetUserId, ct);
        }

        var updated = await _users.FindByIdAsync(targetUserId, ct);
        return OperationResult<UserDto>.Ok(AuthService.ToDto(updated!), $"Statut mis à jour : {newStatus}.");
    }

    public async Task<OperationResult<UserDto>> AssignRoleAsync(
        Guid targetUserId,
        UserRole newRole,
        CancellationToken ct = default)
    {
        var target = await _users.FindByIdAsync(targetUserId, ct);
        if (target is null)
            return OperationResult<UserDto>.Fail(ErrUserNotFound, "Compte cible introuvable.");

        if (target.Role == UserRole.SystemAdmin && newRole != UserRole.SystemAdmin)
        {
            var allUsers = await _users.GetAllAsync(ct);
            int activeSysAdmins = allUsers.Count(u => u.Role == UserRole.SystemAdmin && u.Status == AccountStatus.Active);
            if (activeSysAdmins <= 1)
            {
                return OperationResult<UserDto>.Fail(ErrLastSystemAdmin, "Impossible de rétrograder le dernier super-administrateur.");
            }
        }

        await _users.UpdateRoleAsync(targetUserId, newRole, ct);
        var updated = await _users.FindByIdAsync(targetUserId, ct);
        return OperationResult<UserDto>.Ok(AuthService.ToDto(updated!), $"Rôle attribué : {newRole}.");
    }

    public async Task<OperationResult> SetPrimaryOrganizationAsync(Guid targetUserId, Guid? clubId, CancellationToken ct = default)
    {
        var target = await _users.FindByIdAsync(targetUserId, ct);
        if (target is null)
            return OperationResult.Fail(ErrUserNotFound, "Compte cible introuvable.");

        if (clubId.HasValue && await _clubs.FindByIdAsync(clubId.Value, ct) is null)
            return OperationResult.Fail(ErrClubNotFound, "Club introuvable.");

        await _users.UpdateOrganizationAsync(targetUserId, clubId, ct);
        return OperationResult.Ok("Organisation principale mise à jour.");
    }

    public async Task<OperationResult> AssignClubMembershipAsync(Guid targetUserId, Guid clubId, bool isPrimary = false, CancellationToken ct = default)
    {
        if (await _users.FindByIdAsync(targetUserId, ct) is null)
            return OperationResult.Fail(ErrUserNotFound, "Compte cible introuvable.");

        if (await _clubs.FindByIdAsync(clubId, ct) is null)
            return OperationResult.Fail(ErrClubNotFound, "Club introuvable.");

        await _users.AssignClubAsync(targetUserId, clubId, isPrimary, ct);
        return OperationResult.Ok("Rattachement au club enregistré.");
    }

    public async Task<OperationResult> RemoveClubMembershipAsync(Guid targetUserId, Guid clubId, CancellationToken ct = default)
    {
        if (await _users.FindByIdAsync(targetUserId, ct) is null)
            return OperationResult.Fail(ErrUserNotFound, "Compte cible introuvable.");

        await _users.RemoveClubAsync(targetUserId, clubId, ct);
        return OperationResult.Ok("Rattachement au club retiré.");
    }

    public async Task<IReadOnlyList<ClubDto>> GetUserClubsAsync(Guid userId, CancellationToken ct = default)
    {
        var clubIds = await _users.GetUserClubIdsAsync(userId, ct);
        if (clubIds.Count == 0) return Array.Empty<ClubDto>();

        var all = await _clubs.GetAllAsync(ct);
        var set = clubIds.ToHashSet();
        return all
            .Where(x => set.Contains(x.Club.Id))
            .Select(x => new ClubDto(
                x.Club.Id,
                x.Club.LeagueId,
                x.LeagueName,
                x.Club.Name,
                x.Club.Country,
                x.Club.City,
                x.Club.LogoPath,
                x.Club.LogoUpdatedAt))
            .ToArray();
    }
}
