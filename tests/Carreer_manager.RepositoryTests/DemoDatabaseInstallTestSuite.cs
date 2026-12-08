using Carreer_manager.Development;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.RepositoryTests;

internal static class DemoDatabaseInstallTestSuite
{
    public static void Run(Action<string, Action> check)
    {
        check("[Installation démo] création, vérification et réexécution idempotente", InstallsAndVerifiesIsolatedDatabase);
        check("[Installation démo] refuse un SQLite existant sans marqueur sans le modifier", RefusesUnmarkedExistingDatabase);
        check("[Installation démo] refuse le chemin de la base personnelle", RefusesPersonalDatabasePath);
    }

    private static void InstallsAndVerifiesIsolatedDatabase()
    {
        string path = Path.Combine(Path.GetTempPath(), $"cm_demo_install_{Guid.NewGuid():N}.db");
        string root = FindRepositoryRoot();
        var installer = new DemoDatabaseInstaller();
        try
        {
            DemoDatabaseInstallReport first = installer.InitializeAsync(path, root, "DemoSecure2026").GetAwaiter().GetResult();
            // Compte de base (10) + comptes amateur et semi-pro ; effectifs de 20 joueurs par club
            // et deux saisons complètes (2 × 190 matchs) ajoutés par DemoContentSeeder.
            Assert(first.SchemaVersion == 9 && first.Users == 12 && first.Leagues == 1
                && first.Competitions == 3 && first.Clubs == 20 && first.CompetitionClubLinks == 60
                && first.Players == 402 && first.UserClubLinks == 16
                && first.Matches == 383 && first.Performances > 2,
                "Le rapport de première installation ne contient pas les quantités attendues.");
            Assert(DemoDatabaseInstaller.IsDemoDatabase(path), "Le marqueur d'installation démo est absent.");

            DemoDatabaseInstallReport verified = installer.Verify(path, root);
            Assert(verified.Users == 12 && verified.Players == 402 && verified.Matches == 383 && verified.Performances == first.Performances,
                "La commande de vérification a retourné des quantités incorrectes.");

            DemoDatabaseInstallReport second = installer.InitializeAsync(path, root, "DemoSecure2026").GetAwaiter().GetResult();
            Assert(second.BackupPath is not null && File.Exists(second.BackupPath), "La seconde installation n'a pas créé de sauvegarde.");
            Assert(second.Users == 12 && second.Clubs == 20 && second.Players == 402 && second.UserClubLinks == 16
                && second.Matches == 383 && second.Performances == first.Performances,
                "La réexécution a créé des doublons ou perdu des associations.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            foreach (string file in Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + "*"))
                File.Delete(file);
        }
    }

    private static void RefusesUnmarkedExistingDatabase()
    {
        string path = Path.Combine(Path.GetTempPath(), $"cm_demo_unmarked_{Guid.NewGuid():N}.db");
        try
        {
            using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString()))
            {
                connection.Open();
                using var command = connection.CreateCommand();
                command.CommandText = "CREATE TABLE KeepMe(Value TEXT NOT NULL); INSERT INTO KeepMe VALUES('original');";
                command.ExecuteNonQuery();
            }

            bool rejected = false;
            try { new DemoDatabaseInstaller().InitializeAsync(path, FindRepositoryRoot(), "DemoSecure2026").GetAwaiter().GetResult(); }
            catch (InvalidOperationException) { rejected = true; }
            Assert(rejected, "Une base SQLite non marquée a été acceptée comme base démo.");

            using var checkConnection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly }.ToString());
            checkConnection.Open();
            using var checkCommand = checkConnection.CreateCommand();
            checkCommand.CommandText = "SELECT Value FROM KeepMe;";
            Assert(Convert.ToString(checkCommand.ExecuteScalar()) == "original", "La base non marquée a été modifiée.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static void RefusesPersonalDatabasePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(appData)) return;
        string personal = Path.Combine(appData, "Carreer_manager", "career_manager.db");
        bool rejected = false;
        try { new DemoDatabaseInstaller().InitializeAsync(personal, FindRepositoryRoot(), "DemoSecure2026").GetAwaiter().GetResult(); }
        catch (InvalidOperationException) { rejected = true; }
        Assert(rejected, "Le chemin de la base personnelle a été accepté.");
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? dir = new(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Carreer_manager.slnx"))) return dir.FullName;
        throw new DirectoryNotFoundException("Racine du dépôt introuvable.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
