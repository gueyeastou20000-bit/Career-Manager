using Carreer_manager.Contracts.DTOs;

namespace Carreer_manager.Contracts;

public interface IAuthService
{
    Task<AuthResult> LoginAsync(string email, string password, CancellationToken ct = default);
    Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<OperationResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, string confirmNewPassword, CancellationToken ct = default);
    Task LogoutAsync(CancellationToken ct = default);
}
