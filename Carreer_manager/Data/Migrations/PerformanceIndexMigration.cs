using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>
/// Migration 9 : index de performance.
/// Les requêtes « dernière version d'une note » (NOT EXISTS sur SupersedesRatingId)
/// parcouraient toute la table PlayerMatchRatings pour chaque note : l'analyse d'une
/// compétition prenait 15 à 25 secondes sur la base de démo, moins de 0,1 s avec l'index.
/// </summary>
public sealed class PerformanceIndexMigration : IDatabaseMigration
{
    public int Version => 9;

    public string Description => "Index de performance (révisions des notes, événements par type)";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(transaction);

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE INDEX IF NOT EXISTS IX_PlayerMatchRatings_SupersedesRatingId
                ON PlayerMatchRatings (SupersedesRatingId)
                WHERE SupersedesRatingId IS NOT NULL;
            ANALYZE;
            """;
        command.ExecuteNonQuery();
    }
}
