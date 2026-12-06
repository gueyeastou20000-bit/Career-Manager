using System.Text.RegularExpressions;
using Carreer_manager.Auth.Security;
using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Auth;

public sealed partial class AuthService : IAuthService
{
    public const string ErrEmptyFields = "EMPTY_FIELDS";
    public const string ErrInvalidEmail = "INVALID_EMAIL";
    public const string ErrInvalidCreds = "INVALID_CREDENTIALS";
    public const string ErrAccountPending = "ACCOUNT_PENDING";
    public const string ErrAccountSuspended = "ACCOUNT_SUSPENDED";
    public const string ErrEmailExists = "EMAIL_EXISTS";
    public const string ErrPasswordWeak = "PASSWORD_WEAK";
    public const string ErrPasswordMismatch = "PASSWORD_MISMATCH";
    public const string ErrRoleNotAllowed = "ROLE_NOT_ALLOWED";
    public const string ErrInvalidName = "INVALID_FULL_NAME";
    public const string ErrNotAuthenticated = "NOT_AUTHENTICATED";
    public const string ErrInvalidOrganization = "INVALID_ORGANIZATION";

    private readonly UserRepository _users;
    private readonly IPasswordHasher _hasher;
    private readonly ISessionService _session;

    public AuthService(UserRepository users, IPasswordHasher hasher, ISessionService session)
    {
        _users = users;
        _hasher = hasher;
        _session = session;
    }

    public async Task<AuthResult> LoginAsync(string email, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return AuthResult.Fail(ErrEmptyFields, "Email et mot de passe requis.");
        var normalized = email.Trim().ToLowerInvariant();
        if (normalized.Length > 254 || !EmailRegex().IsMatch(normalized))
            return AuthResult.Fail(ErrInvalidEmail, "Email invalide.");
        User? user;
        try { user = await _users.FindByEmailAsync(normalized, ct); }
        catch (InvalidDataException) { return AuthResult.Fail(ErrInvalidCreds, "Email ou mot de passe incorrect."); }
        // Une ligne historique peut être lue pour M2/M4, mais elle ne constitue
        // pas une identité M3 tant que M3Role n'est pas persisté explicitement.
        if (user is null || user.CanonicalRole is null)
            return AuthResult.Fail(ErrInvalidCreds, "Email ou mot de passe incorrect.");
        if (user is null || !_hasher.Verify(password, user.PasswordHash))
            return AuthResult.Fail(ErrInvalidCreds, "Email ou mot de passe incorrect.");
        if (user.Status == AccountStatus.PendingValidation)
            return AuthResult.Fail(ErrAccountPending, "Compte en attente de validation.");
        if (user.Status == AccountStatus.Suspended)
            return AuthResult.Fail(ErrAccountSuspended, "Compte suspendu.");
        await _users.UpdateLastLoginAsync(user.Id, ct);
        user.LastLoginAt = DateTimeOffset.UtcNow;
        var dto = ToDto(user);
        return AuthResult.Ok(dto, await _session.StartSessionAsync(dto, ct: ct));
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password) || string.IsNullOrWhiteSpace(request.ConfirmPassword) || string.IsNullOrWhiteSpace(request.FullName))
            return AuthResult.Fail(ErrEmptyFields, "Tous les champs sont requis.");
        string fullName = request.FullName.Trim();
        if (fullName.Length < 2 || fullName.Length > 100)
            return AuthResult.Fail(ErrInvalidName, "Le nom complet doit contenir entre 2 et 100 caractères.");
        if (!Enum.IsDefined(typeof(UserRole), request.RequestedRole))
            return AuthResult.Fail(ErrRoleNotAllowed, "Rôle inconnu.");
        if (request.RequestedRole is UserRole.DataModerator or UserRole.Admin or UserRole.SystemAdmin)
            return AuthResult.Fail(ErrRoleNotAllowed, "Ce rôle privilégié ne peut pas être choisi à l'inscription.");
        if (request.Password != request.ConfirmPassword)
            return AuthResult.Fail(ErrPasswordMismatch, "Les mots de passe diffèrent.");
        if (!IsPasswordStrong(request.Password))
            return AuthResult.Fail(ErrPasswordWeak, "Mot de passe trop faible.");
        string email = request.Email.Trim().ToLowerInvariant();
        if (email.Length > 254 || !EmailRegex().IsMatch(email))
            return AuthResult.Fail(ErrInvalidEmail, "Email invalide.");
        if (await _users.EmailExistsAsync(email, ct))
            return AuthResult.Fail(ErrEmailExists, "Email déjà utilisé.");
        if (request.OrganizationId is Guid organization && !await _users.ClubExistsAsync(organization, ct))
            return AuthResult.Fail(ErrInvalidOrganization, "Organisation introuvable.");

        var user = new User { FullName = fullName, Email = email, PasswordHash = _hasher.Hash(request.Password), Role = request.RequestedRole, Status = AccountStatus.PendingValidation, OrganizationId = request.OrganizationId };
        await _users.AddAsync(user, ct);
        return AuthResult.Ok(ToDto(user));
    }

    public async Task<OperationResult> ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, string confirmNewPassword, CancellationToken ct = default)
    {
        if (!_session.IsAuthenticated || _session.CurrentUser?.Id != userId)
            return OperationResult.Fail(ErrNotAuthenticated, "Une session authentifiée est requise.");
        var user = await _users.FindByIdAsync(userId, ct);
        if (user is null || !_hasher.Verify(currentPassword, user.PasswordHash))
            return OperationResult.Fail(ErrInvalidCreds, "Mot de passe incorrect.");
        if (newPassword != confirmNewPassword)
            return OperationResult.Fail(ErrPasswordMismatch, "Les mots de passe diffèrent.");
        if (!IsPasswordStrong(newPassword))
            return OperationResult.Fail(ErrPasswordWeak, "Mot de passe trop faible.");
        await _users.UpdatePasswordHashAsync(userId, _hasher.Hash(newPassword), ct);
        return OperationResult.Ok("Mot de passe mis à jour.");
    }

    public Task LogoutAsync(CancellationToken ct = default) => _session.EndSessionAsync(ct);
    public static UserDto ToDto(User user) => new(user.Id, user.FullName, user.Email, user.Role, user.Status, user.LinkedPlayerId, user.OrganizationId, user.PhotoPath, user.CreatedAt, user.LastLoginAt, user.EmailVerifiedAt);
    public static bool IsPasswordStrong(string password) => !string.IsNullOrEmpty(password) && password.Length >= 8 && password.Length <= 128 && password.Any(char.IsUpper) && password.Any(char.IsLower) && password.Any(char.IsDigit);

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();
}
