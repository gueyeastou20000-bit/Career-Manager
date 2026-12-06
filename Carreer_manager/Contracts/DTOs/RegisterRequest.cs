using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Contracts.DTOs;

public sealed record RegisterRequest(
    string Email,
    string Password,
    string ConfirmPassword,
    string FullName,
    UserRole RequestedRole = UserRole.Player,
    Guid? OrganizationId = null
);
