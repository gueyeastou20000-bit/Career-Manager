using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>
/// Orchestre l'exécution des migrations SQLite.
/// </summary>
public sealed class DatabaseMigrator
{
    private readonly IReadOnlyList<IDatabaseMigration> _migrations;

    public DatabaseMigrator(IEnumerable<IDatabaseMigration> migrations)
    {
        ArgumentNullException.ThrowIfNull(migrations);

        var orderedMigrations = migrations
            .OrderBy(migration => migration.Version)
            .ToArray();

        if (orderedMigrations.Length == 0)
        {
            throw new ArgumentException(
                "Au moins une migration doit être enregistrée.",
                nameof(migrations));
        }

        for (int i = 0; i < orderedMigrations.Length; i++)
        {
            var migration = orderedMigrations[i];

            if (migration.Version <= 0)
            {
                throw new ArgumentException(
                    "La version d'une migration doit être positive.",
                    nameof(migrations));
            }

            if (i > 0 &&
                migration.Version == orderedMigrations[i - 1].Version)
            {
                throw new ArgumentException(
                    $"La version {migration.Version} est déclarée plusieurs fois.",
                    nameof(migrations));
            }

            if (migration.Version != i + 1)
            {
                throw new ArgumentException(
                    $"Migration manquante : version {i + 1}.",
                    nameof(migrations));
            }
        }

        _migrations = orderedMigrations;
    }

    /// <summary>Dernière version de schéma connue de l'application.</summary>
    public int LatestVersion => _migrations[^1].Version;

    /// <summary>
    /// Applique toutes les migrations non encore exécutées.
    /// Retourne la version finale du schéma.
    /// </summary>
    public int ApplyPendingMigrations(SqliteConnection connection)
    {
        ArgumentNullException.ThrowIfNull(connection);

        if (connection.State != System.Data.ConnectionState.Open)
        {
            throw new InvalidOperationException(
                "La connexion SQLite doit être ouverte.");
        }

        int currentVersion = ReadDatabaseVersion(connection);
        int latestVersion = _migrations[^1].Version;

        if (currentVersion < 0)
        {
            throw new InvalidOperationException(
                "La version de la base de données est invalide.");
        }

        if (currentVersion > latestVersion)
        {
            throw new InvalidOperationException(
                $"La base est en version {currentVersion}, " +
                $"mais cette application ne connaît que la version {latestVersion}.");
        }

        foreach (var migration in _migrations)
        {
            if (migration.Version <= currentVersion)
                continue;

            if (migration.Version != currentVersion + 1)
            {
                throw new InvalidOperationException(
                    $"Impossible d'appliquer la migration {migration.Version}. " +
                    $"La version attendue est {currentVersion + 1}.");
            }

            // PRAGMA foreign_keys n'a aucun effet à l'intérieur d'une transaction :
            // il doit être changé avant BeginTransaction.
            bool foreignKeysOff = migration.RequiresForeignKeysOff;
            if (foreignKeysOff)
                ExecutePragma(connection, "PRAGMA foreign_keys = OFF;");

            try
            {
                using var transaction = connection.BeginTransaction();

                migration.Up(connection, transaction);

                if (foreignKeysOff)
                    EnsureNoForeignKeyViolation(connection, transaction, migration.Version);

                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"PRAGMA user_version = {migration.Version};";
                command.ExecuteNonQuery();

                transaction.Commit();
            }
            finally
            {
                if (foreignKeysOff)
                    ExecutePragma(connection, "PRAGMA foreign_keys = ON;");
            }

            currentVersion = migration.Version;

            System.Diagnostics.Debug.WriteLine(
                $"[DATABASE] Migration {migration.Version} appliquée : " +
                migration.Description);
        }

        return currentVersion;
    }

    private static void ExecutePragma(SqliteConnection connection, string pragma)
    {
        using var command = connection.CreateCommand();
        command.CommandText = pragma;
        command.ExecuteNonQuery();
    }

    private static void EnsureNoForeignKeyViolation(
        SqliteConnection connection, SqliteTransaction transaction, int version)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "PRAGMA foreign_key_check;";
        using var reader = command.ExecuteReader();
        if (reader.Read())
        {
            throw new InvalidOperationException(
                $"La migration {version} laisserait une clé étrangère invalide " +
                $"(table {reader.GetString(0)}, ligne {reader.GetValue(1)}). Elle a été annulée.");
        }
    }

    private static int ReadDatabaseVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";

        object? result = command.ExecuteScalar();

        return Convert.ToInt32(result);
    }
}
