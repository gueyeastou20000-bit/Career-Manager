using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

public sealed class SqliteClubRepository : IClubRepository
{
    private readonly DatabaseConnectionFactory _factory;
    public SqliteClubRepository(DatabaseConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    public IReadOnlyList<Club> GetAll() => ReadMany(null);
    public IReadOnlyList<Club> GetByLeagueId(Guid leagueId)
    {
        ValidateId(leagueId);
        return ReadMany(leagueId);
    }
    private IReadOnlyList<Club> ReadMany(Guid? leagueId)
    {
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Id, LeagueId, Name, Country, City, LogoPath, LogoUpdatedAt FROM Clubs " +
            (leagueId.HasValue ? "WHERE LeagueId=$league " : "") + "ORDER BY Name COLLATE NOCASE, Id;";
        if (leagueId.HasValue) cmd.Parameters.AddWithValue("$league", leagueId.Value.ToString("D"));
        using var r = cmd.ExecuteReader(); var rows = new List<Club>();
        while (r.Read()) rows.Add(Map(r));
        return rows;
    }
    public Club? GetById(Guid id)
    {
        ValidateId(id); using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Id, LeagueId, Name, Country, City, LogoPath, LogoUpdatedAt FROM Clubs WHERE Id=$id;";
        cmd.Parameters.AddWithValue("$id", id.ToString("D")); using var r = cmd.ExecuteReader(); return r.Read() ? Map(r) : null;
    }
    public Club? FindByName(string name, SqliteTransaction? transaction = null)
    {
        ValidateName(name); using var scope = SqliteConnectionScope.Open(_factory, transaction); using var cmd = scope.CreateCommand();
        cmd.CommandText = "SELECT Id, LeagueId, Name, Country, City, LogoPath, LogoUpdatedAt FROM Clubs WHERE Name=$name COLLATE NOCASE ORDER BY Id LIMIT 2;";
        cmd.Parameters.AddWithValue("$name", name.Trim()); using var r = cmd.ExecuteReader();
        if (!r.Read()) return null; Club row = Map(r);
        if (r.Read()) throw new InvalidDataException($"Plusieurs clubs portent le nom « {name.Trim()} »; opération annulée pour éviter un doublon.");
        return row;
    }
    public void Add(Club club, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(club); Validate(club); using var scope = SqliteConnectionScope.Open(_factory, transaction); using var cmd = scope.CreateCommand();
        cmd.CommandText = "INSERT INTO Clubs(Id, LeagueId, Name, Country, City, LogoPath, LogoUpdatedAt) VALUES($id,$league,$name,$country,$city,$logo,$updated);";
        Bind(cmd, club); cmd.ExecuteNonQuery();
    }
    public void Update(Club club)
    {
        ArgumentNullException.ThrowIfNull(club); Validate(club); using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE Clubs SET LeagueId=$league, Name=$name, Country=$country, City=$city, LogoPath=$logo, LogoUpdatedAt=$updated WHERE Id=$id;";
        Bind(cmd, club); if (cmd.ExecuteNonQuery() != 1) throw new KeyNotFoundException($"Club introuvable : {club.Id}.");
    }
    private static Club Map(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(0)), LeagueId = r.IsDBNull(1) ? null : Guid.Parse(r.GetString(1)), Name = r.GetString(2), Country = r.GetString(3), City = r.GetString(4),
        LogoPath = r.IsDBNull(5) ? null : r.GetString(5), LogoUpdatedAt = r.IsDBNull(6) ? null : DateTimeOffset.Parse(r.GetString(6), System.Globalization.CultureInfo.InvariantCulture)
    };
    private static void Bind(SqliteCommand c, Club x)
    {
        c.Parameters.AddWithValue("$id", x.Id.ToString("D")); c.Parameters.AddWithValue("$league", x.LeagueId.HasValue ? x.LeagueId.Value.ToString("D") : DBNull.Value);
        c.Parameters.AddWithValue("$name", x.Name.Trim()); c.Parameters.AddWithValue("$country", x.Country ?? string.Empty); c.Parameters.AddWithValue("$city", x.City ?? string.Empty);
        c.Parameters.AddWithValue("$logo", (object?)x.LogoPath ?? DBNull.Value); c.Parameters.AddWithValue("$updated", x.LogoUpdatedAt.HasValue ? x.LogoUpdatedAt.Value.ToString("O") : DBNull.Value);
    }
    private static void Validate(Club x) { ValidateId(x.Id); ValidateName(x.Name); if (x.LeagueId == Guid.Empty) throw new ArgumentException("Identifiant de ligue invalide."); }
    private static void ValidateId(Guid id) { if (id == Guid.Empty) throw new ArgumentException("Identifiant de club vide."); }
    private static void ValidateName(string name) { if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Le nom du club est obligatoire.", nameof(name)); }
}
