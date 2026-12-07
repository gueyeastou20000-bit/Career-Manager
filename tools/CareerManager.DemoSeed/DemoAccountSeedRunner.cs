using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Development;

public sealed record DemoAccountDefinition(string Email, string FullName, UserRole Role);
public sealed record DemoAccountSeedReport(int Created, int AlreadyPresent);

/// <summary>
/// Seed local explicite. Cette classe n'est compilée ni appelée par l'application WinUI.
/// </summary>
public sealed class DemoAccountSeedRunner
{
    public static IReadOnlyList<DemoAccountDefinition> Accounts { get; } =
    [
        new("player@career-manager.test", "Demo Player", UserRole.Player),
        new("player2@career-manager.test", "Demo Player 2", UserRole.Player),
        new("scout@career-manager.test", "Demo Scout", UserRole.Scout),
        new("manager@career-manager.test", "Demo Manager", UserRole.Manager),
        new("analyst@career-manager.test", "Demo Analyst", UserRole.Analyst),
        new("videoanalyst@career-manager.test", "Demo Video Analyst", UserRole.VideoAnalyst),
        new("datamoderator@career-manager.test", "Demo Data Moderator", UserRole.DataModerator),
        new("admin@career-manager.test", "Demo Admin", UserRole.Admin),
        new("systemadmin@career-manager.test", "Demo System Admin", UserRole.SystemAdmin)
    ];

    public Task<DemoAccountSeedReport> RunFromEnvironmentAsync(
        DatabaseInitializer? database = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(Environment.GetEnvironmentVariable("CAREER_MANAGER_DEMO_PASSWORD"), database, cancellationToken);

    public async Task<DemoAccountSeedReport> RunAsync(
        string? password,
        DatabaseInitializer? database = null,
        CancellationToken cancellationToken = default)
    {
        // Vérifier avant DatabaseInitializer.Initialize : une variable absente/faible
        // ne crée pas de fichier SQLite et n'exécute aucune migration.
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException(
                "CAREER_MANAGER_DEMO_PASSWORD est absente. Définissez-la avant d'exécuter le seed.");
        if (!AuthService.IsPasswordStrong(password))
            throw new InvalidOperationException(
                "CAREER_MANAGER_DEMO_PASSWORD ne respecte pas la politique : 8 à 128 caractères, au moins une majuscule, une minuscule et un chiffre.");

        var localDatabase = database ?? new DatabaseInitializer();
        cancellationToken.ThrowIfCancellationRequested();
        localDatabase.Initialize();

        var users = new UserRepository(localDatabase.ConnectionFactory);
        var sessions = new SessionRepository(localDatabase.ConnectionFactory);
        var authentication = new AuthService(users, new BcryptPasswordHasher(), new SessionService(sessions, users));
        int created = 0;
        int existing = 0;

        // Vérifier toutes les collisions avant la première insertion afin qu'une
        // adresse déjà utilisée n'entraîne pas un ensemble partiel de comptes.
        foreach (DemoAccountDefinition account in Accounts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await authentication.ValidateDevelopmentDemoAccountAsync(
                account.Email, account.FullName, account.Role, password, cancellationToken);
        }

        foreach (DemoAccountDefinition account in Accounts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool wasCreated = await authentication.CreateDevelopmentDemoAccountAsync(
                account.Email,
                account.FullName,
                account.Role,
                password,
                cancellationToken);
            if (wasCreated)
                created++;
            else
                existing++;
        }

        return new DemoAccountSeedReport(created, existing);
    }
}
