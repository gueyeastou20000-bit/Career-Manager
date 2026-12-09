namespace Carreer_manager.Development;

using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Services.AI.Authorization;
using Carreer_manager.Services.AI.Abstractions;
using Carreer_manager.Services.AI.Configuration;
using Carreer_manager.Services.AI.Context;
using Carreer_manager.Services.AI.Manager;
using Carreer_manager.Services.AI.Models;
using Carreer_manager.Services.AI.Orchestration;
using Carreer_manager.Services.AI.Providers;

public static class DemoDatabaseCommand
{
    private static readonly HashSet<string> SupportedCommands = new(StringComparer.Ordinal)
    {
        "--init-demo", "--status", "--verify", "--create-elcholo", "--reset-demo", "--smoke-manager-ai", "--seed-demo-content"
    };

    public static bool Handles(string? command) => command is not null && SupportedCommands.Contains(command);

    public static async Task<int> ExecuteAsync(string[] args)
    {
        if (args.Length == 0 || !Handles(args[0]))
            return UsageError();

        try
        {
            bool hasExplicitDatabase = false;
            string? databasePath = null;
            string? repositoryRoot = null;
            for (int index = 1; index < args.Length; index++)
            {
                string option = args[index];
                if (option is not ("--database" or "--repository-root") || index + 1 >= args.Length)
                    return UsageError();
                string value = args[++index];
                if (string.IsNullOrWhiteSpace(value)) return UsageError();
                if (option == "--database")
                {
                    databasePath = value;
                    hasExplicitDatabase = true;
                }
                else repositoryRoot = value;
            }

            if (databasePath is null)
                databasePath = DemoDatabaseInstaller.DefaultDatabasePath;
            repositoryRoot ??= FindRepositoryRoot();

            var installer = new DemoDatabaseInstaller();
            switch (args[0])
            {
                case "--init-demo":
                {
                    string password = ReadPassword();
                    DemoDatabaseInstallReport report = await installer.InitializeAsync(
                        databasePath, repositoryRoot, password);
                    PrintReport("Base de démonstration prête", report);
                    Console.WriteLine("Comptes: elcholo / elcholo@gmail.com, manager@career-manager.test, admin@career-manager.test, player@career-manager.test et player2@career-manager.test (ainsi que Scout, Analyst, VideoAnalyst, DataModerator et SystemAdmin).");
                    Console.WriteLine("Le mot de passe est celui saisi lors de l'installation; il n'est jamais affiché ni stocké en clair.");
                    Console.WriteLine("Pour lancer l'application avec cette base: $env:CAREER_MANAGER_DB_PATH = '" + report.DatabasePath + "'");
                    return 0;
                }
                case "--status":
                {
                    // Codes de sortie lus par Install-DemoDatabase.ps1 :
                    // 0 = base présente avec des comptes ; 2 = absente ; 3 = présente mais sans aucun compte (vide).
                    DemoDatabaseStatus status = DemoDatabaseInstaller.GetStatus(databasePath);
                    Console.WriteLine(status switch
                    {
                        DemoDatabaseStatus.Missing => "absente",
                        DemoDatabaseStatus.Empty => "présente mais sans aucun compte",
                        _ => "présente avec des comptes"
                    });
                    return (int)status;
                }
                case "--verify":
                {
                    DemoDatabaseInstallReport report = installer.Verify(databasePath, repositoryRoot);
                    PrintReport("Vérification réussie", report);
                    return 0;
                }
                case "--create-elcholo":
                {
                    string password = ReadPassword();
                    await installer.EnsureElcholoOnlyAsync(databasePath, password);
                    Console.WriteLine($"Compte {DemoDatabaseInstaller.ElcholoEmail} vérifié/créé dans la base de démonstration.");
                    Console.WriteLine("Le mot de passe n'est ni affiché ni stocké en clair.");
                    return 0;
                }
                case "--seed-demo-content":
                {
                    if (!DemoDatabaseInstaller.IsDemoDatabase(databasePath))
                        throw new InvalidOperationException("--seed-demo-content exige une base de démonstration marquée.");
                    string password = ReadPassword();
                    var database = new DatabaseInitializer(databasePath);
                    database.Initialize();
                    var content = new DemoContentSeeder(database.ConnectionFactory)
                        .Run(DemoDatabaseInstaller.VideoDirectoryFor(databasePath), new BcryptPasswordHasher().Hash(password));
                    Console.WriteLine($"Contenu démo : +{content.PlayersAdded} joueurs, +{content.MatchesAdded} matchs, +{content.EventsAdded} événements, +{content.RatingsAdded} notes, +{content.VideosAdded} vidéos ; effectif minimal {content.MinSquadSize}.");
                    DemoDatabaseInstallReport report = installer.Verify(databasePath, repositoryRoot);
                    PrintReport("Vérification réussie", report);
                    return 0;
                }
                case "--smoke-manager-ai":
                {
                    if (!DemoDatabaseInstaller.IsDemoDatabase(databasePath))
                        throw new InvalidOperationException("Le smoke test exige une base démo marquée.");
                    await RunManagerAiSmokeAsync(databasePath, ReadPassword());
                    return 0;
                }
                case "--reset-demo":
                {
                    if (!hasExplicitDatabase)
                        throw new InvalidOperationException("--reset-demo exige --database explicite et une base portant le marqueur de démonstration.");
                    string backup = installer.Reset(databasePath);
                    Console.WriteLine($"Base de démonstration supprimée après sauvegarde: {backup}");
                    return 0;
                }
                default:
                    return UsageError();
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Opération interrompue : {ex.Message}");
            return 1;
        }
    }

    private static async Task RunManagerAiSmokeAsync(string databasePath, string password)
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")))
            throw new InvalidOperationException("Définissez OPENROUTER_API_KEY dans l'environnement du processus pour tester le fournisseur IA.");

        var database = new DatabaseInitializer(databasePath);
        var users = new UserRepository(database.ConnectionFactory);
        var sessions = new SessionRepository(database.ConnectionFactory);
        var sessionService = new SessionService(sessions, users);
        var auth = new AuthService(users, new BcryptPasswordHasher(), sessionService);
        var login = await auth.LoginAsync("manager@career-manager.test", password);
        if (!login.Success)
            throw new InvalidOperationException("La connexion du compte Manager démo a échoué.");

        var identity = new ManagerCurrentIdentityProvider(sessionService, users);
        var contextEngine = new AiContextEngine(
            identity,
            new AiAuthorizationService(identity),
            new ManagerClubContextAuthorizer(users),
            new ManagerAiContextDataProvider(
                users,
                new SqliteClubRepository(database.ConnectionFactory),
                new SqlitePlayerRepository(database.ConnectionFactory),
                new SqliteMatchPerformanceRepository(database.ConnectionFactory)),
            new AiContextPolicy(
                maxItems: 32,
                maxFieldCharacters: 512,
                maxContextCharacters: 6000,
                allowedFields: new[] { "ClubName", "IsPrimaryClub", "RosterCount", "PositionCounts", "PerformanceRecords", "MinutesPlayed", "Goals", "Assists", "PassesCompleted", "PassesAttempted", "Interceptions", "Tackles" },
                allowedSensitivities: new[] { AiContextSensitivity.Internal }));
        using var httpClient = new HttpClient();
        var provider = new DiagnosticAiProvider(new OpenRouterAiProvider(httpClient, OpenRouterOptions.FromEnvironment()));
        var orchestrator = new AiOrchestrator(contextEngine, provider);
        var assistant = new ManagerAiAnalysisService(sessionService, users, orchestrator);
        var result = await assistant.AnalyzeAsync(
            "Analyse la composition réelle de l'effectif et les performances enregistrées. Signale explicitement les catégories sans données.");
        if (result.Status != AiContextStatus.Success || string.IsNullOrWhiteSpace(result.Answer))
            throw new InvalidOperationException($"Le parcours Manager IA a échoué ({result.Status}/{result.ReasonCode}); fournisseur={provider.ErrorCode?.ToString() ?? "non appelé"}, HTTP={provider.StatusCode?.ToString() ?? "inconnu"}.");
        Console.WriteLine("Smoke test Manager IA réussi avec le périmètre de données autorisé :");
        Console.WriteLine(result.Answer);
        await sessionService.EndSessionAsync();
    }

    private sealed class DiagnosticAiProvider(IAiProvider inner) : IAiProvider
    {
        public AiProviderErrorCode? ErrorCode { get; private set; }
        public System.Net.HttpStatusCode? StatusCode { get; private set; }

        public async Task<AiChatResponse> SendAsync(AiChatRequest request, CancellationToken cancellationToken = default)
        {
            try
            {
                return await inner.SendAsync(request, cancellationToken);
            }
            catch (AiProviderException ex)
            {
                ErrorCode = ex.ErrorCode;
                StatusCode = ex.StatusCode;
                throw;
            }
        }
    }

    private static string ReadPassword()
    {
        string? fromEnvironment = Environment.GetEnvironmentVariable("CAREER_MANAGER_DEMO_PASSWORD");
        if (!string.IsNullOrEmpty(fromEnvironment)) return fromEnvironment;
        if (Console.IsInputRedirected)
            throw new InvalidOperationException("Définissez CAREER_MANAGER_DEMO_PASSWORD ou lancez la commande dans un terminal interactif.");

        Console.Write("Mot de passe commun des comptes de démonstration (saisie masquée): ");
        var password = new System.Text.StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) break;
            if (key.Key == ConsoleKey.Backspace)
            {
                if (password.Length > 0) password.Length--;
                continue;
            }
            if (!char.IsControl(key.KeyChar)) password.Append(key.KeyChar);
        }
        Console.WriteLine();
        return password.ToString();
    }

    private static string FindRepositoryRoot()
    {
        foreach (string startingPath in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
        {
            for (DirectoryInfo? directory = new(Path.GetFullPath(startingPath)); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "Carreer_manager.slnx")))
                    return directory.FullName;
            }
        }
        throw new DirectoryNotFoundException("Racine du dépôt introuvable; passez --repository-root <chemin>.");
    }

    private static void PrintReport(string title, DemoDatabaseInstallReport report)
    {
        Console.WriteLine(title + ".");
        Console.WriteLine($"Base: {report.DatabasePath}");
        Console.WriteLine($"Version du schéma: {report.SchemaVersion}");
        Console.WriteLine($"Données: utilisateurs={report.Users}, ligues={report.Leagues}, compétitions={report.Competitions}, clubs={report.Clubs}, associations compétition-club={report.CompetitionClubLinks}, joueurs={report.Players}, associations utilisateur-club={report.UserClubLinks}, matchs={report.Matches}, performances={report.Performances}.");
        if (report.BackupPath is not null) Console.WriteLine($"Sauvegarde préalable: {report.BackupPath}");
    }

    private static int UsageError()
    {
        Console.Error.WriteLine("Usage: --init-demo|--status|--verify|--create-elcholo|--seed-demo-content|--smoke-manager-ai [--database <fichier.sqlite>] [--repository-root <racine>]\n       --reset-demo --database <fichier.sqlite> [--repository-root <racine>]");
        return 2;
    }
}

