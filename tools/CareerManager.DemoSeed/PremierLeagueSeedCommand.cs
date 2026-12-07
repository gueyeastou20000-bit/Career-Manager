using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Development;

public static class PremierLeagueSeedCommand
{
    private static readonly string[] RequiredPhotos =
    [
        "antoine_martin.jpg", "emma_dubois.jpg", "hugo_lefevre.jpg", "kevin_dubois.jpg",
        "leo_garcia.jpg", "lucas_bernard.jpg", "malik_petit.jpg", "thomas_moreau.jpg"
    ];

    /// <summary>Requires both the exact database and repository-content paths; never guesses the target.</summary>
    public static int Execute(string[] args)
    {
        if (args.Length != 5 || args[0] != "--seed-premier-league" || args[1] != "--database" || args[3] != "--repository-root")
        {
            Console.Error.WriteLine("Usage: --seed-premier-league --database <sqlite-file> --repository-root <Career_Manager repository>");
            return 1;
        }

        try
        {
            string databasePath = Path.GetFullPath(args[2]);
            string repositoryRoot = Path.GetFullPath(args[4]);
            string portraitFolder = Path.Combine(repositoryRoot, "Media", "Players", "Photos");
            string? missingPortrait = RequiredPhotos.Select(name => Path.Combine(portraitFolder, name)).FirstOrDefault(path => !File.Exists(path));
            if (missingPortrait is not null)
                throw new FileNotFoundException("Aucune écriture effectuée : portrait requis introuvable.", missingPortrait);

            string? parent = Path.GetDirectoryName(databasePath);
            if (string.IsNullOrWhiteSpace(parent)) throw new ArgumentException("Chemin de base SQLite invalide.");
            Directory.CreateDirectory(parent);

            string? backupPath = null;
            if (File.Exists(databasePath))
            {
                backupPath = CreateConsistentBackup(databasePath);
                Console.WriteLine($"Sauvegarde SQLite créée avant toute migration ou écriture : {backupPath}");
            }

            var database = new DatabaseInitializer(databasePath);
            database.Initialize();
            var factory = database.ConnectionFactory;
            var seed = new PremierLeagueDemoSeedRunner(
                factory,
                new SqliteLeagueRepository(factory),
                new SqliteClubRepository(factory),
                new SqliteCompetitionRepository(factory),
                new SqlitePlayerRepository(factory));
            PremierLeagueDemoSeedReport report = seed.Run(repositoryRoot);
            Console.WriteLine($"Seed 2026/2027 terminé. Ligue créée: {report.LeagueCreated}; compétition créée: {report.CompetitionCreated}; " +
                $"clubs créés: {report.ClubsCreated}; associations ajoutées: {report.ClubCompetitionLinksCreated}; " +
                $"joueurs créés: {report.PlayersCreated}; joueurs préexistants conservés: {report.PlayersPreserved}.");
            foreach (string note in report.PreservedPlayerClubDifferences) Console.WriteLine($"Donnée préexistante conservée : {note}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Seed Premier League interrompu : {ex.Message}");
            return 1;
        }
    }

    private static string CreateConsistentBackup(string databasePath)
    {
        string backupPath = databasePath + "." + DateTimeOffset.UtcNow.ToString("yyyyMMdd'T'HHmmssfff'Z'") + ".bak";
        var sourceString = new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadOnly }.ToString();
        var destinationString = new SqliteConnectionStringBuilder { DataSource = backupPath, Mode = SqliteOpenMode.ReadWriteCreate }.ToString();
        using var source = new SqliteConnection(sourceString);
        using var destination = new SqliteConnection(destinationString);
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);
        return backupPath;
    }
}
