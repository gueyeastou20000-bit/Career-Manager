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
                _databasePath = envPath;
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
                new EnsureUserSettingsMigration()
            });
    }
    internal DatabaseConnectionFactory ConnectionFactory => _connectionFactory;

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

        int version = _migrator.ApplyPendingMigrations(connection);

        System.Diagnostics.Debug.WriteLine(
            $"[DATABASE] Initialisation terminée. Version du schéma : {version}");
    }
}
