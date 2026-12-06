using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>
/// Contrat commun à toutes les migrations de la base de données.
/// </summary>
public interface IDatabaseMigration
{
    /// <summary>
    /// Numéro unique de la migration.
    /// </summary>
    int Version { get; }

    /// <summary>
    /// Description de la migration.
    /// </summary>
    string Description { get; }

    /// <summary>
    /// Applique la migration dans la transaction fournie.
    /// </summary>
    void Up(SqliteConnection connection, SqliteTransaction transaction);
}