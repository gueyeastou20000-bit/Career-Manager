using Carreer_manager.Auth;
using Carreer_manager.Auth.Security;
using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Development;

public sealed record DemoDatabaseInstallReport(
    string DatabasePath,
    string? BackupPath,
    int SchemaVersion,
    int Users,
    int Leagues,
    int Competitions,
    int Clubs,
    int CompetitionClubLinks,
    int Players,
    int UserClubLinks,
    int Matches,
    int Performances);

/// <summary>Builds and verifies a per-developer SQLite demo database.</summary>
public sealed class DemoDatabaseInstaller
{
    public const int DemoApplicationId = 0x434D444D; // "CMDM"
    public const string DemoDatabaseFileName = "career_manager_demo.db";
    public static readonly Guid ElcholoId = Guid.Parse("20a34f5b-0260-4268-9642-ff38df878d0c");
    public const string ElcholoEmail = "elcholo@gmail.com";

    private static readonly string[] ElcholoClubs =
    [
        "Chelsea", "Arsenal", "Aston Villa", "Manchester United",
        "AFC Bournemouth", "Brentford", "Brighton & Hove Albion", "Crystal Palace"
    ];

    private static readonly string[] ManagerClubs =
    [
        "Liverpool", "Manchester City", "Newcastle United", "Tottenham Hotspur",
        "Coventry City", "Everton", "Fulham", "Hull City"
    ];

    private static readonly string[] RequiredPhotos =
    [
        "antoine_martin.jpg", "emma_dubois.jpg", "hugo_lefevre.jpg", "kevin_dubois.jpg",
        "leo_garcia.jpg", "lucas_bernard.jpg", "malik_petit.jpg", "thomas_moreau.jpg"
    ];

    /// <summary>Dossier des vidéos de démonstration, à côté de la base.</summary>
    /// <summary>Vidéos de démo : Media\Videos à côté de la base (dossier média de l'application).</summary>
    public static string VideoDirectoryFor(string databasePath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath)) ?? ".", "Media", "Videos");

    /// <summary>Ancien emplacement (Videos à côté de la base), repris automatiquement par le seed.</summary>
    public static string LegacyVideoDirectoryFor(string databasePath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(databasePath)) ?? ".", "Videos");

    public static string DefaultDatabasePath
    {
        get
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(localAppData))
                throw new InvalidOperationException("Le dossier LocalAppData est introuvable. Passez --database <chemin>.");
            return Path.Combine(localAppData, "CareerManagerDemo", DemoDatabaseFileName);
        }
    }

    public async Task<DemoDatabaseInstallReport> InitializeAsync(
        string databasePath,
        string repositoryRoot,
        string password,
        CancellationToken cancellationToken = default)
    {
        string target = ValidateTargetPath(databasePath);
        string root = ValidateRepositoryRoot(repositoryRoot);
        ValidatePassword(password);
        ValidatePhotos(root);

        bool existed = File.Exists(target);
        string? backup = null;
        if (existed)
        {
            if (!IsDemoDatabase(target))
                throw new InvalidOperationException("La base cible existe mais n'est pas identifiée comme base de démonstration; aucune écriture n'a été faite.");
            backup = CreateConsistentBackup(target);
        }
        else
        {
            string? parent = Path.GetDirectoryName(target);
            if (string.IsNullOrWhiteSpace(parent))
                throw new ArgumentException("Chemin de base SQLite invalide.", nameof(databasePath));
            Directory.CreateDirectory(parent);
        }

        cancellationToken.ThrowIfCancellationRequested();
        var database = new DatabaseInitializer(target);
        database.Initialize();
        SetDemoMarker(database.ConnectionFactory);

        var factory = database.ConnectionFactory;
        var leagueRepository = new SqliteLeagueRepository(factory);
        var clubRepository = new SqliteClubRepository(factory);
        var competitionRepository = new SqliteCompetitionRepository(factory);
        var playerRepository = new SqlitePlayerRepository(factory);
        var premierLeagueSeed = new PremierLeagueDemoSeedRunner(
            factory, leagueRepository, clubRepository, competitionRepository, playerRepository);
        _ = premierLeagueSeed.Run(root);
        new DemoMatchSeedRunner(factory).Run();

        cancellationToken.ThrowIfCancellationRequested();
        _ = await new DemoAccountSeedRunner().RunAsync(password, database, cancellationToken);
        await EnsureElcholoAsync(factory, password, cancellationToken);
        await EnsureManagerMembershipsAsync(factory, clubRepository, cancellationToken);
        await EnsurePlayerAccountLinkAsync(factory, playerRepository, cancellationToken);
        new DemoContentSeeder(factory).Run(VideoDirectoryFor(target), new BcryptPasswordHasher().Hash(password));

        return Verify(target, root, backup);
    }

    public async Task EnsureElcholoOnlyAsync(
        string databasePath,
        string password,
        CancellationToken cancellationToken = default)
    {
        ValidatePassword(password);
        string target = ValidateTargetPath(databasePath);
        if (!IsDemoDatabase(target))
            throw new InvalidOperationException("--create-elcholo exige une base déjà identifiée comme base de démonstration.");
        var database = new DatabaseInitializer(target);
        await EnsureElcholoAsync(database.ConnectionFactory, password, cancellationToken);
    }

    public DemoDatabaseInstallReport Verify(string databasePath, string repositoryRoot, string? backupPath = null)
    {
        string target = ValidateTargetPath(databasePath);
        string root = ValidateRepositoryRoot(repositoryRoot);
        if (!File.Exists(target) || !IsDemoDatabase(target))
            throw new InvalidOperationException("La base est absente ou n'est pas identifiée comme base de démonstration.");

        var initializer = new DatabaseInitializer(target);
        DatabaseConnectionFactory factory = initializer.ConnectionFactory;
        using var connection = factory.CreateOpenConnection();

        int schemaVersion = ReadInt(connection, "PRAGMA user_version;");
        Require(schemaVersion == 9, $"Version de schéma attendue: 9; trouvée: {schemaVersion}.");
        foreach (string table in new[]
        {
            "Users", "UserSessions", "UserClubs", "Leagues", "Competitions", "CompetitionClubs",
            "Clubs", "Players", "ScoutingReports", "Matches", "MatchEvents", "PitchEvents",
            "MatchPerformances", "MatchTeamStats", "PlayerMatchRatings", "PlayerSeasonStats",
            "PlayerMedia", "DataAuditTickets", "UserSettings", "ScoutEngagements", "SubmittedMatches"
        })
            Require(TableExists(connection, table), $"Table requise absente: {table}.");

        int users = Count(connection, "Users");
        int leagues = Count(connection, "Leagues");
        int competitions = Count(connection, "Competitions");
        int clubs = Count(connection, "Clubs");
        int competitionLinks = Count(connection, "CompetitionClubs");
        int players = Count(connection, "Players");
        int userClubLinks = Count(connection, "UserClubs");
        int matches = Count(connection, "Matches");
        int performances = Count(connection, "MatchPerformances");
        int seededAccounts = CountSeededDemoAccounts(connection);
        Require(seededAccounts == 10, $"10 comptes de démonstration attendus; trouvés: {seededAccounts}.");
        Require(leagues == 1, $"1 ligue attendue; trouvée: {leagues}.");
        Require(competitions >= 1, $"Au moins 1 compétition attendue; trouvée: {competitions}.");
        Require(clubs == 20, $"20 clubs attendus; trouvés: {clubs}.");
        Require(competitionLinks >= 20, $"Au moins 20 associations compétition-club attendues; trouvées: {competitionLinks}.");
        int smallestSquad = ReadInt(connection, "SELECT COALESCE(MIN(n), 0) FROM (SELECT COUNT(p.Id) n FROM Clubs c LEFT JOIN Players p ON p.ClubId = c.Id AND p.Status <> 2 GROUP BY c.Id);");
        Require(smallestSquad >= DemoContentSeeder.MinimumSquadSize,
            $"Chaque club doit compter au moins {DemoContentSeeder.MinimumSquadSize} joueurs; plus petit effectif: {smallestSquad}.");
        Require(userClubLinks >= 16, $"Au moins 16 associations utilisateur-club attendues; trouvées: {userClubLinks}.");
        Require(matches >= 3, $"Au moins 3 matchs de démonstration attendus; trouvés: {matches}.");
        Require(performances >= 2, $"Au moins 2 performances de démonstration attendues; trouvées: {performances}.");

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "SELECT Id FROM Users WHERE Email=$email COLLATE NOCASE AND FullName='elcholo' AND M3Role=$role AND IsActive=1;";
            command.Parameters.AddWithValue("$email", ElcholoEmail);
            command.Parameters.AddWithValue("$role", (int)UserRole.Manager);
            Require(command.ExecuteScalar() is not null, "Compte elcholo absent, inactif ou avec un rôle inattendu.");
        }

        VerifyPlayerAccountLink(connection, "player@career-manager.test", "Lucas Bernard");
        VerifyPlayerAccountLink(connection, "player2@career-manager.test", "Thomas Moreau");

        foreach (string photo in RequiredPhotos)
            Require(File.Exists(Path.Combine(root, "Media", "Players", "Photos", photo)), $"Portrait manquant: {photo}.");

        using (var command = connection.CreateCommand())
        {
            command.CommandText = "PRAGMA foreign_key_check;";
            using var reader = command.ExecuteReader();
            Require(!reader.Read(), "La vérification des clés étrangères a détecté une incohérence.");
        }

        return new DemoDatabaseInstallReport(target, backupPath, schemaVersion, users, leagues,
            competitions, clubs, competitionLinks, players, userClubLinks, matches, performances);
    }

    public string Reset(string databasePath)
    {
        string target = ValidateTargetPath(databasePath);
        if (!File.Exists(target) || !IsDemoDatabase(target))
            throw new InvalidOperationException("La réinitialisation exige un fichier existant identifié comme base de démonstration.");
        string backup = CreateConsistentBackup(target);
        SqliteConnection.ClearAllPools();
        File.Delete(target);
        DeleteSidecar(target + "-wal");
        DeleteSidecar(target + "-shm");
        return backup;
    }

    /// <summary>
    /// État de la base pour l'installation automatique : absente, vide (aucun compte,
    /// par exemple créée par l'application avant le premier remplissage) ou remplie.
    /// </summary>
    public static DemoDatabaseStatus GetStatus(string databasePath)
    {
        if (!File.Exists(databasePath)) return DemoDatabaseStatus.Missing;
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false
        };
        using var connection = new SqliteConnection(builder.ToString());
        connection.Open();
        if (!TableExists(connection, "Users")) return DemoDatabaseStatus.Empty;
        return ReadInt(connection, "SELECT COUNT(*) FROM Users;") == 0
            ? DemoDatabaseStatus.Empty
            : DemoDatabaseStatus.Populated;
    }

    public static bool IsDemoDatabase(string databasePath)
    {
        if (!File.Exists(databasePath)) return false;
        try
        {
            var builder = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                Mode = SqliteOpenMode.ReadOnly
            };
            using var connection = new SqliteConnection(builder.ToString());
            connection.Open();
            return ReadInt(connection, "PRAGMA application_id;") == DemoApplicationId;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    private static async Task EnsureElcholoAsync(
        DatabaseConnectionFactory factory,
        string password,
        CancellationToken cancellationToken)
    {
        var users = new UserRepository(factory);
        var hasher = new BcryptPasswordHasher();
        User? existing = await users.FindByEmailAsync(ElcholoEmail, cancellationToken);
        if (existing is not null)
        {
            Require(existing.Id == ElcholoId && existing.FullName == "elcholo"
                && existing.Role == UserRole.Manager && existing.CanonicalRole == UserRole.Manager
                && existing.Status == AccountStatus.Active && hasher.Verify(password, existing.PasswordHash),
                "Le compte elcholo existant ne correspond pas au compte de démonstration; il a été conservé.");
            return;
        }

        if (await users.FindByIdAsync(ElcholoId, cancellationToken) is not null)
            throw new InvalidOperationException("L'identifiant historique elcholo est déjà utilisé par un autre compte.");

        await users.AddAsync(new User
        {
            Id = ElcholoId,
            FullName = "elcholo",
            Email = ElcholoEmail,
            PasswordHash = hasher.Hash(password),
            Role = UserRole.Manager,
            CanonicalRole = UserRole.Manager,
            LegacyRole = Carreer_manager.Enums.UserRole.Manager,
            Status = AccountStatus.Active
        }, cancellationToken);
    }

    private static async Task EnsureManagerMembershipsAsync(
        DatabaseConnectionFactory factory,
        SqliteClubRepository clubs,
        CancellationToken cancellationToken)
    {
        var users = new UserRepository(factory);
        User elcholo = await users.FindByEmailAsync(ElcholoEmail, cancellationToken)
            ?? throw new InvalidDataException("Compte elcholo manquant après le seed.");
        User manager = await users.FindByEmailAsync("manager@career-manager.test", cancellationToken)
            ?? throw new InvalidDataException("Compte manager de démonstration manquant.");

        await EnsureMembershipSet(users, clubs, elcholo.Id, ElcholoClubs, cancellationToken);
        await EnsureMembershipSet(users, clubs, manager.Id, ManagerClubs, cancellationToken);
    }

    private static async Task EnsureMembershipSet(
        UserRepository users,
        SqliteClubRepository clubs,
        Guid userId,
        IReadOnlyList<string> clubNames,
        CancellationToken cancellationToken)
    {
        for (int index = 0; index < clubNames.Count; index++)
        {
            Club club = clubs.FindByName(clubNames[index])
                ?? throw new InvalidDataException($"Club de démonstration absent: {clubNames[index]}.");
            await users.EnsureClubMembershipAsync(userId, club.Id, index == 0, cancellationToken);
        }
    }

    private static async Task EnsurePlayerAccountLinkAsync(
        DatabaseConnectionFactory factory,
        SqlitePlayerRepository players,
        CancellationToken cancellationToken)
    {
        var users = new UserRepository(factory);
        await EnsurePlayerAccountLink(users, players, "player@career-manager.test", "Lucas Bernard", cancellationToken);
        await EnsurePlayerAccountLink(users, players, "player2@career-manager.test", "Thomas Moreau", cancellationToken);
    }

    private static async Task EnsurePlayerAccountLink(
        UserRepository users,
        SqlitePlayerRepository players,
        string email,
        string playerName,
        CancellationToken cancellationToken)
    {
        Player player = players.GetAll().SingleOrDefault(x => x.FullName == playerName)
            ?? throw new InvalidDataException($"{playerName} est absent ou présent en doublon.");
        User playerAccount = await users.FindByEmailAsync(email, cancellationToken)
            ?? throw new InvalidDataException($"Compte de démonstration absent: {email}.");
        await users.EnsureLinkedPlayerAsync(playerAccount.Id, player.Id, cancellationToken);
    }

    private static void VerifyPlayerAccountLink(SqliteConnection connection, string email, string playerName)
    {
        Guid expectedLinkedPlayer = FindPlayerId(connection, playerName);
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT LinkedPlayerId FROM Users WHERE Email=$email COLLATE NOCASE;";
        command.Parameters.AddWithValue("$email", email);
        object? value = command.ExecuteScalar();
        Require(value is string linked && Guid.TryParse(linked, out Guid parsed) && parsed == expectedLinkedPlayer,
            $"Le compte {email} n'est pas associé à {playerName}.");
    }

    private static void ValidatePassword(string password)
    {
        if (!AuthService.IsPasswordStrong(password))
            throw new InvalidOperationException("Le mot de passe de démonstration doit contenir 8 à 128 caractères, une majuscule, une minuscule et un chiffre.");
    }

    private static void ValidatePhotos(string root)
    {
        string? missing = RequiredPhotos.Select(name => Path.Combine(root, "Media", "Players", "Photos", name))
            .FirstOrDefault(path => !File.Exists(path));
        if (missing is not null)
            throw new FileNotFoundException("Installation annulée avant toute création de base : portrait requis absent.", missing);
    }

    private static string ValidateRepositoryRoot(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        string root = Path.GetFullPath(repositoryRoot);
        if (!File.Exists(Path.Combine(root, "Carreer_manager.slnx")))
            throw new DirectoryNotFoundException("Le dossier donné ne semble pas être la racine de Career Manager.");
        return root;
    }

    private static string ValidateTargetPath(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        string target = Path.GetFullPath(databasePath);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(appData))
        {
            string personal = Path.GetFullPath(Path.Combine(appData, "Carreer_manager", "career_manager.db"));
            if (string.Equals(target, personal, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La base personnelle de Career Manager ne peut pas servir de base de démonstration.");
        }
        return target;
    }

    private static void SetDemoMarker(DatabaseConnectionFactory factory)
    {
        using var connection = factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"PRAGMA application_id = {DemoApplicationId};";
        command.ExecuteNonQuery();
    }

    private static string CreateConsistentBackup(string databasePath)
    {
        string backup = databasePath + "." + Guid.NewGuid().ToString("N") + ".bak";
        var sourceString = new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadOnly }.ToString();
        var destinationString = new SqliteConnectionStringBuilder { DataSource = backup, Mode = SqliteOpenMode.ReadWriteCreate }.ToString();
        using var source = new SqliteConnection(sourceString);
        using var destination = new SqliteConnection(destinationString);
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);
        return backup;
    }

    private static int ReadInt(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static int Count(SqliteConnection connection, string table)
    {
        if (table.Any(ch => !char.IsAsciiLetterOrDigit(ch) && ch != '_'))
            throw new ArgumentException("Nom de table invalide.", nameof(table));
        return ReadInt(connection, $"SELECT COUNT(*) FROM {table};");
    }

    private static int CountSeededDemoAccounts(SqliteConnection connection)
    {
        string[] emails = DemoAccountSeedRunner.Accounts.Select(account => account.Email)
            .Append(ElcholoEmail)
            .ToArray();
        using var command = connection.CreateCommand();
        string[] parameterNames = emails.Select((_, index) => "$email" + index.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        command.CommandText = $"SELECT COUNT(*) FROM Users WHERE Email COLLATE NOCASE IN ({string.Join(",", parameterNames)});";
        for (int index = 0; index < emails.Length; index++)
            command.Parameters.AddWithValue(parameterNames[index], emails[index]);
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool TableExists(SqliteConnection connection, string name)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name=$name;";
        command.Parameters.AddWithValue("$name", name);
        return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture) == 1;
    }

    private static Guid FindPlayerId(SqliteConnection connection, string fullName)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT Id FROM Players WHERE FullName=$name COLLATE NOCASE;";
        command.Parameters.AddWithValue("$name", fullName);
        object? result = command.ExecuteScalar();
        return result is string value && Guid.TryParse(value, out Guid id)
            ? id
            : throw new InvalidDataException($"Joueur absent: {fullName}.");
    }

    private static void DeleteSidecar(string path)
    {
        if (File.Exists(path)) File.Delete(path);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}

public enum DemoDatabaseStatus
{
    Populated = 0,
    Missing = 2,
    Empty = 3
}
