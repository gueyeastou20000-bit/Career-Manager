using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

/// <summary>Migration 4 : métadonnées de médias joueurs, sans blobs de fichiers.</summary>
public sealed class PlayerMediaSchemaMigration : IDatabaseMigration
{
    public int Version => 5;
    public string Description => "Références externes photo/vidéo des joueurs";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS PlayerMedia (
                Id TEXT PRIMARY KEY,
                PlayerId TEXT NOT NULL,
                FilePath TEXT NOT NULL,
                MediaType INTEGER NOT NULL CHECK (MediaType IN (0, 1)),
                Description TEXT NULL CHECK (Description IS NULL OR length(Description) <= 500),
                AddedAt TEXT NOT NULL,
                FOREIGN KEY (PlayerId) REFERENCES Players(Id) ON DELETE CASCADE
            );
            CREATE INDEX IF NOT EXISTS IX_PlayerMedia_PlayerId_AddedAt
                ON PlayerMedia(PlayerId, AddedAt DESC);
            """;
        command.ExecuteNonQuery();
    }
}
