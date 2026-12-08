using Carreer_manager.Data.Migrations;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class DatabaseInitializer
{
    private readonly string _databasePath;
    private readonly DatabaseConnectionFactory _connectionFactory;
    private readonly DatabaseMigrator _migrator;

    public DatabaseInitializer(string? databasePath = null)
    {
        if (!string.IsNullOrWhiteSpace(databasePath))
        {
            _databasePath = databasePath;
        }
        else
        {
            string? envPath = Environment.GetEnvironmentVariable("CAREER_MANAGER_DB_PATH");
            if (!string.IsNullOrWhiteSpace(envPath))
            {
                // Accepte %LOCALAPPDATA%\... (launchSettings.json partagé entre les membres de l'équipe).
                _databasePath = Environment.ExpandEnvironmentVariables(envPath);
            }
            else
            {
                string appData = Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData);

                string folder = Path.Combine(appData, "Carreer_manager");

                _databasePath = Path.Combine(folder, "career_manager.db");
            }
        }

        string? directory = Path.GetDirectoryName(_databasePath);

        if (string.IsNullOrWhiteSpace(directory))
        {
            throw new InvalidOperationException(
                "Impossible de déterminer le dossier de la base de données.");
        }

        Directory.CreateDirectory(directory);

        _connectionFactory = new DatabaseConnectionFactory(ConnectionString);

        _migrator = new DatabaseMigrator(
            new IDatabaseMigration[]
            {
                new InitialSchemaMigration(),
                new AddUserSettingsMigration(),
                new MatchPerformanceSchemaMigration(),
                new AuthSessionSchemaMigration(),
                new PlayerMediaSchemaMigration(),
                new EnsureUserSettingsMigration(),
                new ScoutingWorkflowMigration(),
                new DataIntegrityMigration(),
                new PerformanceIndexMigration()
            });
    }
    internal DatabaseConnectionFactory ConnectionFactory => _connectionFactory;

    /// <summary>Chemin complet du fichier SQLite utilisé.</summary>
    public string DatabasePath => Path.GetFullPath(_databasePath);

    /// <summary>
    /// Dossier média associé à la base : « Media » à côté du fichier SQLite.
    /// Les médias y sont référencés par des chemins relatifs, ce qui rend la base
    /// portable d'un PC à l'autre (avec son dossier Media).
    /// </summary>
    public string MediaRoot => Path.Combine(Path.GetDirectoryName(DatabasePath) ?? ".", "Media");

    public string ConnectionString => new SqliteConnectionStringBuilder
    {
        DataSource = _databasePath,
        Mode = SqliteOpenMode.ReadWriteCreate,
        Cache = SqliteCacheMode.Shared
    }.ToString();

    public void Initialize()
    {
        using var connection = _connectionFactory.CreateOpenConnection();

        System.Diagnostics.Debug.WriteLine(
            $"[DATABASE] Connexion ouverte : {connection.DataSource}");

        System.Diagnostics.Debug.WriteLine(
            $"[DATABASE] Fichier présent : {File.Exists(connection.DataSource)}");

        BackupBeforeUpgrade(connection);

        int version = _migrator.ApplyPendingMigrations(connection);

        System.Diagnostics.Debug.WriteLine(
            $"[DATABASE] Initialisation terminée. Version du schéma : {version}");
    }

    /// <summary>
    /// Avant de faire évoluer une base existante, en garde une copie cohérente
    /// à côté du fichier : career_manager.db.avant-v8.bak (une seule fois par version).
    /// </summary>
    private void BackupBeforeUpgrade(SqliteConnection connection)
    {
        using var read = connection.CreateCommand();
        read.CommandText = "PRAGMA user_version;";
        int current = Convert.ToInt32(read.ExecuteScalar());
        int latest = _migrator.LatestVersion;
        if (current <= 0 || current >= latest)
            return;

        string backupPath = $"{DatabasePath}.avant-v{latest}.bak";
        if (File.Exists(backupPath))
            return;

        using var backup = connection.CreateCommand();
        backup.CommandText = "VACUUM INTO $path;";
        backup.Parameters.AddWithValue("$path", backupPath);
        backup.ExecuteNonQuery();
        System.Diagnostics.Debug.WriteLine($"[DATABASE] Sauvegarde avant migration : {backupPath}");
    }
}
