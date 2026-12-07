using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>
/// Compatibility migration for databases created by the previous M4/M3 chain,
/// where schema version 2 was used for matches instead of UserSettings.
/// </summary>
public sealed class EnsureUserSettingsMigration : IDatabaseMigration
{
    public int Version => 6;

    public string Description => "Compatibilité : garantit la table UserSettings";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);
        new AddUserSettingsMigration().Up(connection, transaction);
    }
}
