using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>Owns a regular repository connection, or borrows the connection of a seed transaction.</summary>
internal sealed class SqliteConnectionScope : IDisposable
{
    private readonly bool _ownsConnection;

    private SqliteConnectionScope(SqliteConnection connection, SqliteTransaction? transaction, bool ownsConnection)
    {
        Connection = connection;
        Transaction = transaction;
        _ownsConnection = ownsConnection;
    }

    public SqliteConnection Connection { get; }
    public SqliteTransaction? Transaction { get; }

    public static SqliteConnectionScope Open(DatabaseConnectionFactory factory, SqliteTransaction? transaction)
    {
        ArgumentNullException.ThrowIfNull(factory);
        if (transaction is null)
            return new SqliteConnectionScope(factory.CreateOpenConnection(), null, ownsConnection: true);

        SqliteConnection connection = transaction.Connection
            ?? throw new InvalidOperationException("La transaction SQLite n'est plus associée à une connexion.");
        if (connection.State != System.Data.ConnectionState.Open)
            throw new InvalidOperationException("La connexion de transaction SQLite n'est pas ouverte.");
        return new SqliteConnectionScope(connection, transaction, ownsConnection: false);
    }

    public SqliteCommand CreateCommand()
    {
        SqliteCommand command = Connection.CreateCommand();
        command.Transaction = Transaction;
        return command;
    }

    public void Dispose()
    {
        if (_ownsConnection)
            Connection.Dispose();
    }
}
