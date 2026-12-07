using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;
using System.Globalization;

namespace Carreer_manager.Data.Repositories.SQLite;

public sealed class SqliteCompetitionRepository : ICompetitionRepository
{
    private readonly DatabaseConnectionFactory _factory;
    public SqliteCompetitionRepository(DatabaseConnectionFactory factory) => _factory = factory ?? throw new ArgumentNullException(nameof(factory));
    public IReadOnlyList<Competition> GetAll()
    {
        using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = Select + " ORDER BY Name COLLATE NOCASE, Season DESC, Id;"; using var r = cmd.ExecuteReader();
        var rows = new List<Competition>(); while (r.Read()) rows.Add(Map(r)); return rows;
    }
    public Competition? GetById(Guid id)
    {
        ValidateId(id); using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand(); cmd.CommandText = Select + " WHERE Id=$id;";
        cmd.Parameters.AddWithValue("$id", id.ToString("D")); using var r = cmd.ExecuteReader(); return r.Read() ? Map(r) : null;
    }
    public Competition? FindByNameAndSeason(string name, string season, SqliteTransaction? transaction = null)
    {
        ValidateText(name, nameof(name)); ValidateText(season, nameof(season)); using var scope = SqliteConnectionScope.Open(_factory, transaction); using var cmd = scope.CreateCommand();
        cmd.CommandText = Select + " WHERE Name=$name COLLATE NOCASE AND Season=$season COLLATE NOCASE ORDER BY Id LIMIT 2;";
        cmd.Parameters.AddWithValue("$name", name.Trim()); cmd.Parameters.AddWithValue("$season", season.Trim()); using var r = cmd.ExecuteReader();
        if (!r.Read()) return null; Competition row = Map(r);
        if (r.Read()) throw new InvalidDataException($"Plusieurs compétitions « {name.Trim()} » / « {season.Trim()} » existent; opération annulée.");
        return row;
    }
    public IReadOnlyList<Guid> GetClubIds(Guid competitionId)
    {
        ValidateId(competitionId); using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = "SELECT ClubId FROM CompetitionClubs WHERE CompetitionId=$id ORDER BY ClubId;"; cmd.Parameters.AddWithValue("$id", competitionId.ToString("D"));
        using var r = cmd.ExecuteReader(); var ids = new List<Guid>(); while (r.Read()) ids.Add(Guid.Parse(r.GetString(0))); return ids;
    }
    public void Add(Competition x, SqliteTransaction? transaction = null)
    {
        ArgumentNullException.ThrowIfNull(x); Validate(x); using var scope = SqliteConnectionScope.Open(_factory, transaction); using var cmd = scope.CreateCommand();
        cmd.CommandText = "INSERT INTO Competitions(Id,LeagueId,Name,Season,Type,Country,StartDate,EndDate,IsActive) VALUES($id,$league,$name,$season,$type,$country,$start,$end,$active);"; Bind(cmd, x); cmd.ExecuteNonQuery();
    }
    public void Update(Competition x)
    {
        ArgumentNullException.ThrowIfNull(x); Validate(x); using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = "UPDATE Competitions SET LeagueId=$league,Name=$name,Season=$season,Type=$type,Country=$country,StartDate=$start,EndDate=$end,IsActive=$active WHERE Id=$id;"; Bind(cmd, x);
        if (cmd.ExecuteNonQuery() != 1) throw new KeyNotFoundException($"Compétition introuvable : {x.Id}.");
    }
    public bool AddClub(Guid competitionId, Guid clubId, SqliteTransaction? transaction = null)
    {
        ValidateId(competitionId); ValidateId(clubId); using var scope = SqliteConnectionScope.Open(_factory, transaction); using var cmd = scope.CreateCommand();
        cmd.CommandText = "INSERT OR IGNORE INTO CompetitionClubs(CompetitionId,ClubId) VALUES($competition,$club);";
        cmd.Parameters.AddWithValue("$competition", competitionId.ToString("D")); cmd.Parameters.AddWithValue("$club", clubId.ToString("D")); return cmd.ExecuteNonQuery() == 1;
    }
    public bool RemoveClub(Guid competitionId, Guid clubId)
    {
        ValidateId(competitionId); ValidateId(clubId); using var c = _factory.CreateOpenConnection(); using var cmd = c.CreateCommand();
        cmd.CommandText = "DELETE FROM CompetitionClubs WHERE CompetitionId=$competition AND ClubId=$club;";
        cmd.Parameters.AddWithValue("$competition", competitionId.ToString("D")); cmd.Parameters.AddWithValue("$club", clubId.ToString("D")); return cmd.ExecuteNonQuery() == 1;
    }
    private const string Select = "SELECT Id,LeagueId,Name,Season,Type,Country,StartDate,EndDate,IsActive FROM Competitions";
    private static Competition Map(SqliteDataReader r) => new()
    {
        Id = Guid.Parse(r.GetString(0)), LeagueId = r.IsDBNull(1) ? null : Guid.Parse(r.GetString(1)), Name = r.GetString(2), Season = r.GetString(3), Type = r.GetInt32(4), Country = r.GetString(5),
        StartDate = r.IsDBNull(6) ? null : DateOnly.ParseExact(r.GetString(6), "yyyy-MM-dd", CultureInfo.InvariantCulture), EndDate = r.IsDBNull(7) ? null : DateOnly.ParseExact(r.GetString(7), "yyyy-MM-dd", CultureInfo.InvariantCulture), IsActive = r.GetInt32(8) != 0
    };
    private static void Bind(SqliteCommand c, Competition x)
    {
        c.Parameters.AddWithValue("$id", x.Id.ToString("D")); c.Parameters.AddWithValue("$league", x.LeagueId.HasValue ? x.LeagueId.Value.ToString("D") : DBNull.Value);
        c.Parameters.AddWithValue("$name", x.Name.Trim()); c.Parameters.AddWithValue("$season", x.Season.Trim()); c.Parameters.AddWithValue("$type", x.Type); c.Parameters.AddWithValue("$country", x.Country ?? string.Empty);
        c.Parameters.AddWithValue("$start", x.StartDate.HasValue ? x.StartDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value);
        c.Parameters.AddWithValue("$end", x.EndDate.HasValue ? x.EndDate.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : DBNull.Value); c.Parameters.AddWithValue("$active", x.IsActive ? 1 : 0);
    }
    private static void Validate(Competition x)
    {
        ValidateId(x.Id); ValidateText(x.Name, nameof(x.Name)); ValidateText(x.Season, nameof(x.Season)); if (x.LeagueId == Guid.Empty) throw new ArgumentException("Identifiant de ligue invalide.");
        if (x.Type < 0) throw new ArgumentOutOfRangeException(nameof(x.Type)); if (x.StartDate.HasValue && x.EndDate.HasValue && x.EndDate < x.StartDate) throw new ArgumentException("La date de fin précède la date de début.");
    }
    private static void ValidateId(Guid id) { if (id == Guid.Empty) throw new ArgumentException("Identifiant vide."); }
    private static void ValidateText(string s, string name) { if (string.IsNullOrWhiteSpace(s)) throw new ArgumentException("Valeur obligatoire.", name); }
}
