using Carreer_manager.Domain.Enums;
using Carreer_manager.Development;
using Carreer_manager.Models;

namespace Carreer_manager.Auth;

/// <summary>
/// Fichier compilé uniquement par l'outil local de seed et par son projet de tests.
/// Il étend l'AuthService existant sans ajouter de provisionnement privilégié à l'application.
/// </summary>
public sealed partial class AuthService
{
    internal async Task ValidateDevelopmentDemoAccountAsync(
        string email,
        string fullName,
        UserRole role,
        string password,
        CancellationToken cancellationToken = default)
    {
        ValidateDemoAccountDefinition(email, fullName, role, password);
        User? existing = await _users.FindByEmailAsync(email, cancellationToken);
        if (existing is not null && !IsSameDemoAccount(existing, email, fullName, role, password))
            throw new InvalidOperationException(
                $"L’adresse réservée {email} appartient déjà à un compte différent ou configuré autrement. Aucun compte existant n’a été modifié.");
    }

    internal async Task<bool> CreateDevelopmentDemoAccountAsync(
        string email,
        string fullName,
        UserRole role,
        string password,
        CancellationToken cancellationToken = default)
    {
        ValidateDemoAccountDefinition(email, fullName, role, password);

        User? existing = await _users.FindByEmailAsync(email, cancellationToken);
        if (existing is not null)
        {
            if (!IsSameDemoAccount(existing, email, fullName, role, password))
                throw new InvalidOperationException(
                    $"L’adresse réservée {email} appartient déjà à un compte différent ou configuré autrement. Aucun compte existant n’a été modifié.");

            return false;
        }

        var user = new User
        {
            Id = Guid.NewGuid(),
            FullName = fullName,
            Email = email.ToLowerInvariant(),
            PasswordHash = _hasher.Hash(password),
            Role = role,
            CanonicalRole = role,
            // Aucun équivalent legacy n'est inventé pour Analyst ou Admin.
            LegacyRole = null,
            Status = AccountStatus.Active,
            CreatedAt = DateTimeOffset.UtcNow,
            OrganizationId = null,
            LinkedPlayerId = null
        };

        // UserRepository persiste M3Role symboliquement et n'attribue aucun club si
        // OrganizationId est null. Aucun droit global ni permission n'est créé ici.
        await _users.AddAsync(user, cancellationToken);
        return true;
    }

    private static void ValidateDemoAccountDefinition(string email, string fullName, UserRole role, string password)
    {
        if (string.IsNullOrWhiteSpace(password) || !IsPasswordStrong(password))
            throw new InvalidOperationException(
                "Le mot de passe de démonstration est absent ou invalide. Il doit comporter 8 à 128 caractères, au moins une majuscule, une minuscule et un chiffre.");

        DemoAccountDefinition? expected = DemoAccountSeedRunner.Accounts
            .SingleOrDefault(account => account.Email.Equals(email, StringComparison.OrdinalIgnoreCase));
        if (expected is null || expected.Role != role || expected.FullName != fullName)
            throw new InvalidOperationException(
                "Le seed ne peut provisionner que les huit comptes de démonstration définis dans son catalogue.");
        if (!EmailRegex().IsMatch(email) || fullName.Length is < 2 or > 100)
            throw new InvalidOperationException("Les coordonnées du compte de démonstration sont invalides.");
    }

    private bool IsSameDemoAccount(User existing, string email, string fullName, UserRole role, string password) =>
        existing.Email.Equals(email, StringComparison.OrdinalIgnoreCase)
        && existing.FullName == fullName
        && existing.Role == role
        && existing.CanonicalRole == role
        && existing.Status == AccountStatus.Active
        && _hasher.Verify(password, existing.PasswordHash);
}
