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
    // Codes d'erreur exposés aux vues et modules
    public const string ErrEmptyFields       = "EMPTY_FIELDS";
    public const string ErrInvalidEmail      = "INVALID_EMAIL";
    public const string ErrInvalidFullName   = "INVALID_FULL_NAME";
    public const string ErrPasswordMismatch  = "PASSWORD_MISMATCH";
    public const string ErrPasswordWeak      = "PASSWORD_WEAK";
    public const string ErrRoleNotAllowed    = "ROLE_NOT_ALLOWED";
    public const string ErrInvalidOrg        = "INVALID_ORGANIZATION";
    public const string ErrEmailExists       = "EMAIL_EXISTS";
    public const string ErrInvalidCreds      = "INVALID_CREDENTIALS";
    public const string ErrAccountPending    = "ACCOUNT_PENDING";
    public const string ErrAccountSuspended  = "ACCOUNT_SUSPENDED";
    public const string ErrUserNotFound      = "USER_NOT_FOUND";

    private static readonly UserRole[] SelfRegistrableRoles =
    {
        UserRole.Player,
        UserRole.Scout,
        UserRole.Manager,
        UserRole.Analyst,
        UserRole.VideoAnalyst
    };

    private readonly UserRepository _users;
    private readonly ClubRepository? _clubs;
    private readonly IPasswordHasher _hasher;
    private readonly ISessionService _session;

    public AuthService(
        UserRepository users,
        IPasswordHasher hasher,
        ISessionService session,
        ClubRepository? clubs = null)
    {
        _users = users;
        _hasher = hasher;
        _session = session;
        _clubs = clubs;
    }

    public async Task<AuthResult> LoginAsync(string email, string password, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            return AuthResult.Fail(ErrEmptyFields, "L'adresse email et le mot de passe sont obligatoires.");

        var normalizedEmail = email.Trim();
        if (!EmailRegex().IsMatch(normalizedEmail))
            return AuthResult.Fail(ErrInvalidEmail, "Format d'adresse email invalide.");

        var user = await _users.FindByEmailAsync(normalizedEmail, ct);
        if (user is null)
            return AuthResult.Fail(ErrInvalidCreds, "Email ou mot de passe incorrect.");

        if (!_hasher.Verify(password, user.PasswordHash))
            return AuthResult.Fail(ErrInvalidCreds, "Email ou mot de passe incorrect.");

        if (user.Status == AccountStatus.Suspended)
            return AuthResult.Fail(ErrAccountSuspended, "Ce compte est suspendu. Contactez un administrateur.");

        if (user.Status == AccountStatus.PendingValidation)
            return AuthResult.Fail(ErrAccountPending, "Ce compte est en attente de validation par un administrateur.");

        await _users.UpdateLastLoginAsync(user.Id, ct);
        user.LastLoginAt = DateTimeOffset.UtcNow;

        var dto = ToDto(user);
        var session = await _session.StartSessionAsync(dto, ct: ct);
        return AuthResult.Ok(dto, session);
    }

    public async Task<AuthResult> RegisterAsync(RegisterRequest req, CancellationToken ct = default)
    {
        if (req is null ||
            string.IsNullOrWhiteSpace(req.Email) ||
            string.IsNullOrWhiteSpace(req.Password) ||
            string.IsNullOrWhiteSpace(req.ConfirmPassword) ||
            string.IsNullOrWhiteSpace(req.FullName))
        {
            return AuthResult.Fail(ErrEmptyFields, "Tous les champs obligatoires doivent être renseignés.");
        }

        string fullName = req.FullName.Trim();
        if (fullName.Length < 2 || fullName.Length > 100)
            return AuthResult.Fail(ErrInvalidFullName, "Le nom complet doit contenir entre 2 et 100 caractères.");

        string email = req.Email.Trim().ToLowerInvariant();
        if (email.Length > 254 || !EmailRegex().IsMatch(email))
            return AuthResult.Fail(ErrInvalidEmail, "Adresse email invalide.");

        if (req.Password != req.ConfirmPassword)
            return AuthResult.Fail(ErrPasswordMismatch, "Les mots de passe ne correspondent pas.");

        if (!IsPasswordStrong(req.Password))
            return AuthResult.Fail(ErrPasswordWeak, "Le mot de passe doit contenir au moins 8 caractères, dont 1 majuscule, 1 minuscule et 1 chiffre.");

        if (!SelfRegistrableRoles.Contains(req.RequestedRole))
            return AuthResult.Fail(ErrRoleNotAllowed, "Ce rôle privilégié ne peut pas être attribué lors de l'inscription.");

        if (req.OrganizationId.HasValue && _clubs is not null)
        {
            var club = await _clubs.FindByIdAsync(req.OrganizationId.Value, ct);
            if (club is null)
                return AuthResult.Fail(ErrInvalidOrg, "Le club de rattachement sélectionné est introuvable.");
        }

        if (await _users.EmailExistsAsync(email, ct))
            return AuthResult.Fail(ErrEmailExists, "Cette adresse email est déjà utilisée.");

        var user = new User
        {
            FullName = fullName,
            Email = email,
            PasswordHash = _hasher.Hash(req.Password),
            Role = req.RequestedRole,
            OrganizationId = req.OrganizationId,
            Status = AccountStatus.PendingValidation,
            CreatedAt = DateTimeOffset.UtcNow
        };

        await _users.AddAsync(user, ct);
        return AuthResult.Ok(ToDto(user));
    }

    public async Task<OperationResult> ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        string confirmNewPassword,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(currentPassword) ||
            string.IsNullOrWhiteSpace(newPassword) ||
            string.IsNullOrWhiteSpace(confirmNewPassword))
        {
            return OperationResult.Fail(ErrEmptyFields, "Tous les champs de mot de passe sont obligatoires.");
        }

        if (newPassword != confirmNewPassword)
            return OperationResult.Fail(ErrPasswordMismatch, "Les nouveaux mots de passe ne correspondent pas.");

        if (!IsPasswordStrong(newPassword))
            return OperationResult.Fail(ErrPasswordWeak, "Le nouveau mot de passe doit contenir au moins 8 caractères, dont 1 majuscule, 1 minuscule et 1 chiffre.");

        var user = await _users.FindByIdAsync(userId, ct);
        if (user is null)
            return OperationResult.Fail(ErrUserNotFound, "Utilisateur introuvable.");

        if (!_hasher.Verify(currentPassword, user.PasswordHash))
            return OperationResult.Fail(ErrInvalidCreds, "Le mot de passe actuel est incorrect.");

        var newHash = _hasher.Hash(newPassword);
        await _users.UpdatePasswordHashAsync(userId, newHash, ct);
        return OperationResult.Ok("Mot de passe mis à jour avec succès.");
    }

    public Task LogoutAsync(CancellationToken ct = default)
        => _session.EndSessionAsync(ct);

    public static bool IsPasswordStrong(string password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < 8 || password.Length > 128)
            return false;

        bool hasUpper = password.Any(char.IsUpper);
        bool hasLower = password.Any(char.IsLower);
        bool hasDigit = password.Any(char.IsDigit);
        return hasUpper && hasLower && hasDigit;
    }

    public static UserDto ToDto(User u) => new(
        u.Id,
        u.FullName,
        u.Email,
        u.Role,
        u.Status,
        u.LinkedPlayerId,
        u.OrganizationId,
        u.PhotoPath,
        u.CreatedAt,
        u.LastLoginAt,
        u.EmailVerifiedAt);

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant)]
    private static partial Regex EmailRegex();
}
