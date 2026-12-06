using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// Écrit un import complet dans une seule transaction SQLite, en réutilisant
/// les méthodes d'insertion des repositories du module matchs.
/// </summary>
public sealed class SqliteMatchImportWriter : IMatchImportWriter
{
    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqliteMatchImportWriter(DatabaseConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public void Write(IReadOnlyList<MatchImportBatch> batches)
    {
        ArgumentNullException.ThrowIfNull(batches);
        if (batches.Count == 0) return;

        using var connection = _connectionFactory.CreateOpenConnection();
        using var transaction = connection.BeginTransaction();
        try
        {
            foreach (var batch in batches)
            {
                if (batch.NewMatch is not null)
                    SqliteMatchRepository.Insert(connection, transaction, batch.NewMatch);

                foreach (var stats in batch.TeamStats)
                    SqliteMatchRepository.UpsertTeamStats(connection, transaction, stats);

                foreach (var performance in batch.Performances)
                    SqliteMatchPerformanceRepository.Insert(connection, transaction, performance);

                foreach (var matchEvent in batch.Events)
                    SqliteMatchEventRepository.Insert(connection, transaction, matchEvent);
            }

            transaction.Commit();
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }
}
