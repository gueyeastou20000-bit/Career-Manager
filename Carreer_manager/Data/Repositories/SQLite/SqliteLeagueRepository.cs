using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Data.Repositories.SQLite;

public sealed class SqliteLeagueRepository : ILeagueRepository
{
    private readonly DatabaseConnectionFactory _factory;
    public SqliteLeagueRepository(DatabaseConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    public IReadOnlyList<League> GetAll()
    {
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, Country, Tier, LogoPath, LogoUpdatedAt FROM Leagues ORDER BY Name COLLATE NOCASE, Id;";
        using var r = cmd.ExecuteReader();
        var rows = new List<League>();
        while (r.Read()) rows.Add(Map(r));
        return rows;
    }

    public League? GetById(Guid id)
    {
        ValidateId(id);
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, Country, Tier, LogoPath, LogoUpdatedAt FROM Leagues WHERE Id=$id;";
        cmd.Parameters.AddWithValue("$id", id.ToString("D"));
        using var r = cmd.ExecuteReader();
        return r.Read() ? Map(r) : null;
    }

    public League? FindByName(string name, SqliteTransaction? transaction = null)
    {
        ValidateName(name);
        using var scope = SqliteConnectionScope.Open(_factory, transaction);
        using var cmd = scope.CreateCommand();
        cmd.CommandText = "SELECT Id, Name, Country, Tier, LogoPath, LogoUpdatedAt FROM Leagues WHERE Name = $name COLLATE NOCASE ORDER BY Id LIMIT 2;";
        cmd.Parameters.AddWithValue("$name", name.Trim());
        using var r = cmd.ExecuteReader();
        if (!r.Read()) return null;
        League result = Map(r);
        if (r.Read()) throw new InvalidDataException($"Plusieurs ligues portent le nom « {name.Trim()} »; opération annulée pour éviter un doublon.");
        return result;
    }

    public void Add(League league, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(league);
        Validate(league);
        using var scope = SqliteConnectionScope.Open(_factory, transaction);
        using var cmd = scope.CreateCommand();
        cmd.CommandText = "INSERT INTO Leagues(Id, Name, Country, Tier, LogoPath, LogoUpdatedAt) VALUES($id,$name,$country,$tier,$logo,$updated);";
        Bind(cmd, league);
        cmd.ExecuteNonQuery();
    }

    public void Update(League league)
    {
        ArgumentNullException.ThrowIfNull(league);
        Validate(league);
        using var c = _factory.CreateOpenConnection();
        using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE Leagues SET Name=$name, Country=$country, Tier=$tier, LogoPath=$logo, LogoUpdatedAt=$updated WHERE Id=$id;";
        Bind(cmd, league);
        if (cmd.ExecuteNonQuery() != 1) throw new KeyNotFoundException($"Ligue introuvable : {league.Id}.");
    }

    private static League Map(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(0)), Name = r.GetString(1), Country = r.GetString(2), Tier = r.GetInt32(3),
        LogoPath = r.IsDBNull(4) ? null : r.GetString(4),
        LogoUpdatedAt = r.IsDBNull(5) ? null : DateTimeOffset.Parse(r.GetString(5), System.Globalization.CultureInfo.InvariantCulture)
    };
    private static void Bind(SqliteCommand c, League x)
    {
        c.Parameters.AddWithValue("$id", x.Id.ToString("D")); c.Parameters.AddWithValue("$name", x.Name.Trim());
        c.Parameters.AddWithValue("$country", x.Country ?? string.Empty); c.Parameters.AddWithValue("$tier", x.Tier);
        c.Parameters.AddWithValue("$logo", (object?)x.LogoPath ?? DBNull.Value);
        c.Parameters.AddWithValue("$updated", x.LogoUpdatedAt.HasValue ? x.LogoUpdatedAt.Value.ToString("O") : DBNull.Value);
    }
    private static void Validate(League x)
    {
        ValidateId(x.Id); ValidateName(x.Name);
        if (x.Tier < 1) throw new ArgumentOutOfRangeException(nameof(x.Tier));
    }
    private static void ValidateId(Guid id) { if (id == Guid.Empty) throw new ArgumentException("Identifiant de ligue vide."); }
    private static void ValidateName(string name) { if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("Le nom de la ligue est obligatoire.", nameof(name)); }
}
