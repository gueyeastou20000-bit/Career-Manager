using Carreer_manager.Data;
using Carreer_manager.Data.Repositories.SQLite;
using Carreer_manager.Development;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Carreer_manager.Services.ReferenceData;
using Microsoft.Data.Sqlite;
using System.Xml.Linq;

namespace Carreer_manager.RepositoryTests;

public static class PremierLeagueDemoSeedTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        string path = Path.Combine(Path.GetTempPath(), $"career_pl_seed_{Guid.NewGuid():N}.db");
        try
        {
            var db = new DatabaseInitializer(path);
            db.Initialize();
            var factory = new DatabaseConnectionFactory(db.ConnectionString);
            AddElcholoFixture(factory);
            var leagues = new SqliteLeagueRepository(factory);
            var clubs = new SqliteClubRepository(factory);
            var competitions = new SqliteCompetitionRepository(factory);
            var players = new SqlitePlayerRepository(factory);
            var seeder = new PremierLeagueDemoSeedRunner(factory, leagues, clubs, competitions, players);
            string root = FindRepositoryRoot();

            check("Seed PL : crée les 20 clubs, 20 associations et huit joueurs distincts", () =>
            {
                PremierLeagueDemoSeedReport first = seeder.Run(root);
                if (!first.LeagueCreated || !first.CompetitionCreated || first.ClubsCreated != 20 ||
                    first.ClubCompetitionLinksCreated != 20 || first.PlayersCreated != 8)
                    throw new Exception("Le rapport du seed n'indique pas les créations attendues.");
                Competition competition = competitions.FindByNameAndSeason("Premier League", "2026/2027")
                    ?? throw new Exception("Compétition absente après le seed.");
                if (competitions.GetClubIds(competition.Id).Count != 20 || clubs.GetAll().Count != 20)
                    throw new Exception("La compétition ne comporte pas exactement 20 clubs.");
                var seededPlayers = players.GetAll().Where(p => DemoPlayerNames.Contains(p.FullName)).ToArray();
                if (seededPlayers.Length != 8 || seededPlayers.Select(p => p.ClubId).Distinct().Count() != 8)
                    throw new Exception("Les huit joueurs ne sont pas affectés à huit clubs distincts.");
                if (seededPlayers.Any(p => p.BirthDate != DateOnly.MinValue || p.Status != ValidationStatus.PendingVerification))
                    throw new Exception("Les valeurs initiales des joueurs ne respectent pas le modèle.");
                if (Scalar(factory, "SELECT COUNT(*) FROM Players WHERE BirthDate <> '0001-01-01';") != 0)
                    throw new Exception("La date inconnue n'est pas stockée sous la sentinelle DateOnly.MinValue.");
                foreach (Player seededPlayer in seededPlayers)
                {
                    string? photo = seededPlayer.PhotoPath;
                    if (string.IsNullOrWhiteSpace(photo) || Path.IsPathRooted(photo) ||
                        !File.Exists(Path.Combine(root, photo.Replace('/', Path.DirectorySeparatorChar))))
                        throw new Exception("Un portrait est absent ou son chemin est absolu.");
                }
            });

            check("Seed PL : seconde exécution sans doublons", () =>
            {
                PremierLeagueDemoSeedReport second = seeder.Run(root);
                if (second.LeagueCreated || second.CompetitionCreated || second.ClubsCreated != 0 ||
                    second.ClubCompetitionLinksCreated != 0 || second.PlayersCreated != 0 || second.PlayersPreserved != 8)
                    throw new Exception("La seconde exécution n'est pas idempotente.");
                if (leagues.GetAll().Count != 1 || clubs.GetAll().Count != 20 || competitions.GetAll().Count != 1 || players.GetAll().Count != 8)
                    throw new Exception("Des doublons ont été créés.");
            });

            check("Seed PL : conserve les champs préexistants des joueurs et clubs", () =>
            {
                Player lucas = players.GetAll().Single(p => p.FullName == "Lucas Bernard");
                lucas.CurrentClub = "Club modifié par utilisateur";
                lucas.PhotoPath = null;
                lucas.Status = ValidationStatus.Verified;
                players.Update(lucas);
                Club arsenal = clubs.FindByName("Arsenal") ?? throw new Exception("Arsenal absent.");
                arsenal.City = "Ville locale personnalisée";
                clubs.Update(arsenal);
                _ = seeder.Run(root);
                Player savedPlayer = players.GetById(lucas.Id)!;
                Club savedClub = clubs.GetById(arsenal.Id)!;
                if (savedPlayer.CurrentClub != "Club modifié par utilisateur" || savedPlayer.PhotoPath is not null || savedPlayer.Status != ValidationStatus.Verified)
                    throw new Exception("Les champs du joueur ont été écrasés.");
                if (savedClub.City != "Ville locale personnalisée") throw new Exception("Les champs du club ont été écrasés.");
            });

            check("Seed PL : ne modifie pas l'utilisateur elcholo", () => AssertElcholoUnchanged(factory));

            check("Seed PL : portrait manquant arrête le processus avant toute écriture", () =>
            {
                int before = clubs.GetAll().Count;
                bool failed = false;
                try { _ = seeder.Run(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))); }
                catch (FileNotFoundException) { failed = true; }
                if (!failed || clubs.GetAll().Count != before) throw new Exception("Le portrait manquant n'a pas arrêté le seed sans écriture.");
            });

            check("Seed PL : rollback complet après une erreur d'insertion tardive", () => AssertRollbackAfterLateFailure(root));

            check("ReferenceDataService : consultation par repositories", () =>
            {
                var service = new ReferenceDataService(leagues, clubs, competitions);
                if (service.GetLeagues().Count != 1 || service.GetClubs().Count != 20 || service.GetCompetitions().Count != 1)
                    throw new Exception("Le service de référence ne retourne pas les données persistées.");
            });

            check("Fallbacks génériques : SVG locaux présents et valides", () =>
            {
                foreach (string name in new[] { "UnknownPlayer.svg", "UnknownClub.svg", "UnknownLeague.svg" })
                {
                    string file = Path.Combine(root, "Carreer_manager", "Assets", name);
                    if (!File.Exists(file)) throw new Exception($"Ressource absente : {name}.");
                    _ = XDocument.Load(file);
                }
            });
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            DeleteDatabaseFiles(path);
        }
    }

    private static void AssertRollbackAfterLateFailure(string repositoryRoot)
    {
        string path = Path.Combine(Path.GetTempPath(), $"career_pl_rollback_{Guid.NewGuid():N}.db");
        try
        {
            var database = new DatabaseInitializer(path);
            database.Initialize();
            var factory = new DatabaseConnectionFactory(database.ConnectionString);
            AddElcholoFixture(factory);
            using (var connection = factory.CreateOpenConnection())
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    CREATE TRIGGER FailLateSeedPlayer BEFORE INSERT ON Players
                    WHEN NEW.FullName = 'Léo Garcia'
                    BEGIN SELECT RAISE(ABORT, 'forced late seed failure'); END;
                    """;
                command.ExecuteNonQuery();
            }

            var leagues = new SqliteLeagueRepository(factory);
            var clubs = new SqliteClubRepository(factory);
            var competitions = new SqliteCompetitionRepository(factory);
            var players = new SqlitePlayerRepository(factory);
            var seeder = new PremierLeagueDemoSeedRunner(factory, leagues, clubs, competitions, players);
            bool failed = false;
            try { _ = seeder.Run(repositoryRoot); }
            catch (SqliteException) { failed = true; }
            if (!failed) throw new Exception("Le test trigger n'a pas provoqué l'échec attendu.");
            if (Scalar(factory, "SELECT COUNT(*) FROM Leagues;") != 0 ||
                Scalar(factory, "SELECT COUNT(*) FROM Competitions;") != 0 ||
                Scalar(factory, "SELECT COUNT(*) FROM Clubs;") != 0 ||
                Scalar(factory, "SELECT COUNT(*) FROM CompetitionClubs;") != 0 ||
                Scalar(factory, "SELECT COUNT(*) FROM Players;") != 0)
                throw new Exception("Des écritures du seed ont survécu au rollback.");
            AssertElcholoUnchanged(factory);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            DeleteDatabaseFiles(path);
        }
    }

    private static void AddElcholoFixture(DatabaseConnectionFactory factory)
    {
        using var connection = factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "INSERT INTO Users (Id, FullName, Email, Role, IsActive) VALUES ($id, 'elcholo', 'elcholo@test.invalid', 0, 1);";
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.ExecuteNonQuery();
    }

    private static void AssertElcholoUnchanged(DatabaseConnectionFactory factory)
    {
        using var connection = factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Users WHERE FullName='elcholo' AND Email='elcholo@test.invalid' AND Role=0 AND IsActive=1;";
        if (Convert.ToInt32(command.ExecuteScalar()) != 1) throw new Exception("Le compte de fixture elcholo a été modifié ou supprimé.");
    }

    private static int Scalar(DatabaseConnectionFactory factory, string sql)
    {
        using var connection = factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static void DeleteDatabaseFiles(string path)
    {
        foreach (string file in new[] { path, path + "-wal", path + "-shm" })
            if (File.Exists(file)) File.Delete(file);
    }

    private static readonly string[] DemoPlayerNames =
    ["Lucas Bernard", "Thomas Moreau", "Hugo Lefèvre", "Emma Dubois", "Malik Petit", "Antoine Martin", "Kévin Dubois", "Léo Garcia"];

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? dir = new(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Carreer_manager.slnx"))) return dir.FullName;
        throw new DirectoryNotFoundException("Racine Career Manager introuvable depuis le dossier courant du test.");
    }
}
