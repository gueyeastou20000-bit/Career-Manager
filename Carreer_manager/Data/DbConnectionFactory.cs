using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

public sealed class DbConnectionFactory
{
    private readonly string _connectionString;

    public string DatabasePath { get; }

    public DbConnectionFactory(string dbFileName = "career_manager.db", string? customDirectory = null)
    {
        string folder;
        if (!string.IsNullOrWhiteSpace(customDirectory))
        {
            folder = customDirectory;
        }
        else
        {
            // LocalApplicationData : emplacement standard pour données applicatives WinUI
            folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CareerManager");
        }

        Directory.CreateDirectory(folder);

        DatabasePath = Path.IsPathRooted(dbFileName)
            ? dbFileName
            : Path.Combine(folder, dbFileName);

        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Cache = SqliteCacheMode.Shared
        }.ToString();

        System.Diagnostics.Debug.WriteLine($"[DB] Fichier utilisé : {DatabasePath}");
    }

    public SqliteConnection Create() => new(_connectionString);
}
