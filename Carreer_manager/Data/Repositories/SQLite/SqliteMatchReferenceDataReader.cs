using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using static Carreer_manager.Data.Repositories.SQLite.MatchSqliteValues;

namespace Carreer_manager.Data.Repositories.SQLite;

/// <summary>
/// ADAPTATEUR PROVISOIRE, en lecture seule, des tables Leagues et Clubs.
/// Ces tables appartiennent aux modules championnats/clubs, qui n'exposent pas
/// encore de repository. Dès leur publication, remplacer cette classe par un
/// adaptateur qui délègue à ces repositories, sans changer
/// <see cref="IMatchReferenceDataReader"/>. Aucune écriture n'est effectuée ici.
/// </summary>
public sealed class SqliteMatchReferenceDataReader : IMatchReferenceDataReader
{
    private readonly DatabaseConnectionFactory _connectionFactory;

    public SqliteMatchReferenceDataReader(DatabaseConnectionFactory connectionFactory)
    {
        ArgumentNullException.ThrowIfNull(connectionFactory);
        _connectionFactory = connectionFactory;
    }

    public IReadOnlyList<CompetitionReference> GetCompetitions() =>
        QueryCompetitions("ORDER BY Name COLLATE NOCASE", null);

    public CompetitionReference? GetCompetition(Guid id) =>
        QueryCompetitions("WHERE Id = $id", Id(id)).FirstOrDefault();

    public IReadOnlyList<ClubReference> GetClubs() =>
        QueryClubs("ORDER BY Name COLLATE NOCASE", null);

    public ClubReference? GetClub(Guid id) =>
        QueryClubs("WHERE Id = $id", Id(id)).FirstOrDefault();

    private List<CompetitionReference> QueryCompetitions(string clause, string? id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT Id, Name, Country, LogoPath FROM Leagues {clause};";
        if (id is not null)
            command.Parameters.AddWithValue("$id", id);

        var list = new List<CompetitionReference>();
        using var r = command.ExecuteReader();
        while (r.Read())
        {
            list.Add(new CompetitionReference(
                ReadGuid(r, 0), r.GetString(1), r.GetString(2),
                r.IsDBNull(3) ? null : r.GetString(3)));
        }
        return list;
    }

    private List<ClubReference> QueryClubs(string clause, string? id)
    {
        using var connection = _connectionFactory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT Id, LeagueId, Name, LogoPath FROM Clubs {clause};";
        if (id is not null)
            command.Parameters.AddWithValue("$id", id);

        var list = new List<ClubReference>();
        using var r = command.ExecuteReader();
        while (r.Read())
        {
            list.Add(new ClubReference(
                ReadGuid(r, 0), ReadNullableGuid(r, 1), r.GetString(2),
                r.IsDBNull(3) ? null : r.GetString(3)));
        }
        return list;
    }
}
