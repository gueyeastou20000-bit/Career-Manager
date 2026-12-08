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

    /// <summary>
    /// Vrai pour une migration qui reconstruit une table (procédure SQLite
    /// « créer, copier, supprimer, renommer ») : le migrateur désactive alors
    /// les clés étrangères pendant la migration, puis vérifie l'intégrité
    /// avec PRAGMA foreign_key_check avant de valider.
    /// </summary>
    bool RequiresForeignKeysOff => false;
}