
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data;

/// <summary>
/// Centralise la création des connexions SQLite.
/// Chaque connexion active systématiquement les clés étrangères.
/// </summary>
public sealed class DatabaseConnectionFactory
{
    private readonly string _connectionString;

    public DatabaseConnectionFactory(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        _connectionString = connectionString;
    }

    /// <summary>
    /// Crée et ouvre une connexion SQLite prête à être utilisée.
    /// L'appelant est responsable de sa libération avec using.
    /// </summary>
    public SqliteConnection CreateOpenConnection()
    {
        var connection = new SqliteConnection(_connectionString);

        try
        {
            connection.Open();

            using var command = connection.CreateCommand();
            command.CommandText = "PRAGMA foreign_keys = ON;";
            command.ExecuteNonQuery();

            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }
}
