using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Migrations;

public sealed class AddUserSettingsMigration : IDatabaseMigration
{
    public int Version => 2;

    public string Description => "Ajout de la table UserSettings (préférences utilisateur).";

    public void Up(SqliteConnection connection, SqliteTransaction transaction)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
CREATE TABLE IF NOT EXISTS UserSettings (
    UserId TEXT PRIMARY KEY NOT NULL,
    Theme TEXT NOT NULL DEFAULT 'System',
    AccentColor TEXT NOT NULL DEFAULT 'Blue',
    FontScale REAL NOT NULL DEFAULT 1.0 CHECK (FontScale BETWEEN 0.85 AND 1.3),
    Language TEXT NOT NULL DEFAULT 'fr',
    NotificationsEnabled INTEGER NOT NULL DEFAULT 1 CHECK (NotificationsEnabled IN (0, 1)),
    StartPage TEXT NOT NULL DEFAULT 'Home',
    UpdatedAt TEXT NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
);";
        command.ExecuteNonQuery();
    }
}