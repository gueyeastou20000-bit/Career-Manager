namespace Carreer_manager.Services.Settings;

public enum PasswordChangeResult
{
    Success,
    WrongCurrentPassword,
    WeakPassword,
    Mismatch,
    Error
}

/// <summary>
/// Contrat à implémenter par le membre responsable de l'authentification.
/// </summary>
public interface IPasswordService
{
    PasswordChangeResult ChangePassword(
        Guid userId, string currentPassword, string newPassword, string confirmPassword);
}

/// <summary>
/// SERVICE FACTICE : valide seulement le format et n'enregistre RIEN.
/// À remplacer par l'implémentation réelle de l'authentification.
/// </summary>
public sealed class MockPasswordService : IPasswordService
{
    public PasswordChangeResult ChangePassword(
        Guid userId, string currentPassword, string newPassword, string confirmPassword)
    {
        if (string.IsNullOrEmpty(currentPassword))
            return PasswordChangeResult.WrongCurrentPassword;

        if (newPassword != confirmPassword)
            return PasswordChangeResult.Mismatch;

        if (newPassword.Length < 8)
            return PasswordChangeResult.WeakPassword;

        return PasswordChangeResult.Success;
    }
}