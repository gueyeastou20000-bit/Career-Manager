using System.Globalization;
using Carreer_manager.Data;

namespace Carreer_manager.Services.Analysis;

public sealed record CompetitionOption(Guid Id, string Name)
{
    public override string ToString() => Name;
}

public sealed record LeaderRow(int Rank, string PlayerName, string Team, string Value, string Detail);

public sealed record StandingRow(int Rank, string Team, int Played, int Won, int Drawn, int Lost, int GoalsFor, int GoalsAgainst, int Points)
{
    public int GoalDifference => GoalsFor - GoalsAgainst;
    public string GoalDifferenceText => GoalDifference > 0 ? $"+{GoalDifference}" : GoalDifference.ToString(CultureInfo.InvariantCulture);
}

public sealed record SeasonSummary(string Season, int Matches, int Goals, double GoalsPerMatch, int YellowCards, int RedCards, string Champion, string TopScorer);

public sealed record CompetitionOverview(int Matches, int Goals, double GoalsPerMatch, int YellowCards, int RedCards, int HomeWins, int Draws, int AwayWins);

public sealed record CompetitionAnalysis(
    CompetitionOverview Overview,
    IReadOnlyList<SeasonSummary> Seasons,
    IReadOnlyList<StandingRow> Standings,
    IReadOnlyList<LeaderRow> TopScorers,
    IReadOnlyList<LeaderRow> TopAssists,
    IReadOnlyList<LeaderRow> YellowCards,
    IReadOnlyList<LeaderRow> RedCards,
    IReadOnlyList<LeaderRow> BestRatings,
    IReadOnlyList<LeaderRow> Goalkeepers);

/// <summary>
/// Statistiques d'une compétition sur une saison ou toutes ses saisons,
/// calculées à partir des matchs terminés, du fil des événements et des évaluations.
/// </summary>
public sealed class CompetitionAnalysisService
{
    private const int Top = 10;
    private readonly DatabaseConnectionFactory _factory;

    public CompetitionAnalysisService(DatabaseConnectionFactory factory) =>
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    public IReadOnlyList<CompetitionOption> GetCompetitions()
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT l.Id, l.Name FROM Leagues l
            WHERE EXISTS (SELECT 1 FROM Matches m JOIN Competitions c ON c.Id = m.CompetitionId WHERE c.LeagueId = l.Id)
            ORDER BY l.Name;
            """;
        using var reader = command.ExecuteReader();
        var result = new List<CompetitionOption>();
        while (reader.Read()) result.Add(new CompetitionOption(Guid.Parse(reader.GetString(0)), reader.GetString(1)));
        return result;
    }

    public IReadOnlyList<string> GetSeasons(Guid competitionId)
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT Season FROM Matches WHERE CompetitionId IN (SELECT Id FROM Competitions WHERE LeagueId=$c) AND Status=2 ORDER BY Season DESC;";
        command.Parameters.AddWithValue("$c", competitionId.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<string>();
        while (reader.Read()) result.Add(reader.GetString(0));
        return result;
    }

    /// <param name="season">null = toutes les saisons cumulées.</param>
    public CompetitionAnalysis Analyze(Guid competitionId, string? season)
    {
        using var connection = _factory.CreateOpenConnection();
        string scope = "m.CompetitionId IN (SELECT Id FROM Competitions WHERE LeagueId = $c) AND m.Status = 2 AND ($season = '' OR m.Season = $season)";
        var p = new (string, object)[] { ("$c", competitionId.ToString("D")), ("$season", season ?? string.Empty) };

        var overview = ReadOverview(connection, scope, p);
        var seasons = season is null
            ? GetSeasons(competitionId).Select(s => ReadSeasonSummary(connection, competitionId, s)).ToArray()
            : Array.Empty<SeasonSummary>();
        var standings = season is null ? Array.Empty<StandingRow>() : ReadStandings(connection, scope, p);

        string teamOf = "CASE e.Side WHEN 0 THEN m.HomeTeamName ELSE m.AwayTeamName END";
        var scorers = Leaders(connection, $"""
            SELECT pl.FullName, MAX({teamOf}), COUNT(*) AS v, SUM(CASE WHEN e.Type = 6 THEN 1 ELSE 0 END)
            FROM MatchEvents e JOIN Matches m ON m.Id = e.MatchId JOIN Players pl ON pl.Id = e.PlayerId
            WHERE {scope} AND e.Type IN (4, 6)
            GROUP BY e.PlayerId ORDER BY v DESC, pl.FullName LIMIT {Top};
            """, p, r => ($"{r.GetInt32(2)} buts", r.GetInt32(3) > 0 ? $"dont {r.GetInt32(3)} sur penalty" : string.Empty));

        var assists = Leaders(connection, $"""
            SELECT pl.FullName, MAX({teamOf}), COUNT(*) AS v, COUNT(DISTINCT e.MatchId)
            FROM MatchEvents e JOIN Matches m ON m.Id = e.MatchId JOIN Players pl ON pl.Id = e.RelatedPlayerId
            WHERE {scope} AND e.Type = 4 AND e.RelatedPlayerId IS NOT NULL
            GROUP BY e.RelatedPlayerId ORDER BY v DESC, pl.FullName LIMIT {Top};
            """, p, r => ($"{r.GetInt32(2)} passes D", $"{r.GetInt32(3)} matchs décisifs"));

        var yellows = Leaders(connection, $"""
            SELECT pl.FullName, MAX({teamOf}), COUNT(*) AS v, SUM(CASE WHEN e.Type = 9 THEN 1 ELSE 0 END)
            FROM MatchEvents e JOIN Matches m ON m.Id = e.MatchId JOIN Players pl ON pl.Id = e.PlayerId
            WHERE {scope} AND e.Type IN (8, 9)
            GROUP BY e.PlayerId ORDER BY v DESC, pl.FullName LIMIT {Top};
            """, p, r => ($"{r.GetInt32(2)} jaunes", r.GetInt32(3) > 0 ? $"{r.GetInt32(3)} second(s) jaune(s)" : string.Empty));

        var reds = Leaders(connection, $"""
            SELECT pl.FullName, MAX({teamOf}), COUNT(*) AS v, SUM(CASE WHEN e.Type = 10 THEN 1 ELSE 0 END)
            FROM MatchEvents e JOIN Matches m ON m.Id = e.MatchId JOIN Players pl ON pl.Id = e.PlayerId
            WHERE {scope} AND e.Type IN (9, 10)
            GROUP BY e.PlayerId ORDER BY v DESC, pl.FullName LIMIT {Top};
            """, p, r => ($"{r.GetInt32(2)} rouges", r.GetInt32(3) > 0 ? $"{r.GetInt32(3)} rouge(s) direct(s)" : "sur second jaune"));

        int minRated = Math.Max(3, overview.Matches / 40);
        var ratings = Leaders(connection, $"""
            SELECT pl.FullName, MAX(CASE mp.TeamSide WHEN 0 THEN m.HomeTeamName ELSE m.AwayTeamName END), AVG(r.Overall) AS v, COUNT(*)
            FROM PlayerMatchRatings r
            JOIN Matches m ON m.Id = r.MatchId
            JOIN Players pl ON pl.Id = r.PlayerId
            LEFT JOIN MatchPerformances mp ON mp.MatchId = r.MatchId AND mp.PlayerId = r.PlayerId
            WHERE {scope} AND NOT EXISTS (SELECT 1 FROM PlayerMatchRatings n WHERE n.SupersedesRatingId = r.Id)
            GROUP BY r.PlayerId HAVING COUNT(*) >= {minRated}
            ORDER BY v DESC, pl.FullName LIMIT {Top};
            """, p, r => ($"{r.GetDouble(2).ToString("0.00", CultureInfo.GetCultureInfo("fr-FR"))} / 10", $"{r.GetInt32(3)} matchs notés"));

        var keepers = Leaders(connection, $"""
            SELECT pl.FullName, MAX(CASE mp.TeamSide WHEN 0 THEN m.HomeTeamName ELSE m.AwayTeamName END),
                   SUM(CASE WHEN (mp.TeamSide = 0 AND m.AwayScore = 0) OR (mp.TeamSide = 1 AND m.HomeScore = 0) THEN 1 ELSE 0 END) AS cs,
                   COUNT(*) AS played,
                   SUM(CASE mp.TeamSide WHEN 0 THEN m.AwayScore ELSE m.HomeScore END) AS conceded
            FROM MatchPerformances mp
            JOIN Matches m ON m.Id = mp.MatchId
            JOIN Players pl ON pl.Id = mp.PlayerId
            WHERE {scope} AND mp.MinutesPlayed > 0 AND (mp.Position LIKE 'G%' OR pl.PrimaryPosition LIKE 'Gardien%')
            GROUP BY mp.PlayerId HAVING played >= 3
            ORDER BY cs DESC, (1.0 * conceded / played) ASC LIMIT {Top};
            """, p, r =>
            {
                int played = r.GetInt32(3);
                double perMatch = played == 0 ? 0 : (double)r.GetInt32(4) / played;
                return ($"{r.GetInt32(2)} clean sheets", $"{played} matchs · {perMatch.ToString("0.00", CultureInfo.GetCultureInfo("fr-FR"))} but encaissé / match");
            });

        return new CompetitionAnalysis(overview, seasons, standings, scorers, assists, yellows, reds, ratings, keepers);
    }

    private static CompetitionOverview ReadOverview(Microsoft.Data.Sqlite.SqliteConnection connection, string scope, (string, object)[] p)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT COUNT(*), COALESCE(SUM(m.HomeScore + m.AwayScore), 0),
                   SUM(CASE WHEN m.HomeScore > m.AwayScore THEN 1 ELSE 0 END),
                   SUM(CASE WHEN m.HomeScore = m.AwayScore THEN 1 ELSE 0 END),
                   SUM(CASE WHEN m.HomeScore < m.AwayScore THEN 1 ELSE 0 END),
                   (SELECT COUNT(*) FROM MatchEvents e JOIN Matches m ON m.Id = e.MatchId WHERE {scope} AND e.Type IN (8, 9)),
                   (SELECT COUNT(*) FROM MatchEvents e JOIN Matches m ON m.Id = e.MatchId WHERE {scope} AND e.Type IN (9, 10))
            FROM Matches m WHERE {scope};
            """;
        foreach (var (name, value) in p) command.Parameters.AddWithValue(name, value);
        using var r = command.ExecuteReader();
        r.Read();
        int matches = r.GetInt32(0), goals = r.GetInt32(1);
        int Safe(int i) => r.IsDBNull(i) ? 0 : r.GetInt32(i);
        return new CompetitionOverview(matches, goals, matches == 0 ? 0 : (double)goals / matches,
            Safe(5), Safe(6), Safe(2), Safe(3), Safe(4));
    }

    private static SeasonSummary ReadSeasonSummary(Microsoft.Data.Sqlite.SqliteConnection connection, Guid competitionId, string season)
    {
        string scope = "m.CompetitionId IN (SELECT Id FROM Competitions WHERE LeagueId = $c) AND m.Status = 2 AND ($season = '' OR m.Season = $season)";
        var p = new (string, object)[] { ("$c", competitionId.ToString("D")), ("$season", season) };
        var o = ReadOverview(connection, scope, p);
        var standings = ReadStandings(connection, scope, p);
        string topScorer = "—";
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"""
                SELECT pl.FullName, COUNT(*) AS v FROM MatchEvents e JOIN Matches m ON m.Id = e.MatchId JOIN Players pl ON pl.Id = e.PlayerId
                WHERE {scope} AND e.Type IN (4, 6) GROUP BY e.PlayerId ORDER BY v DESC, pl.FullName LIMIT 1;
                """;
            foreach (var (name, value) in p) command.Parameters.AddWithValue(name, value);
            using var r = command.ExecuteReader();
            if (r.Read()) topScorer = $"{r.GetString(0)} ({r.GetInt32(1)})";
        }
        return new SeasonSummary(season, o.Matches, o.Goals, o.GoalsPerMatch, o.YellowCards, o.RedCards,
            standings.Count > 0 ? $"{standings[0].Team} ({standings[0].Points} pts)" : "—", topScorer);
    }

    private static IReadOnlyList<StandingRow> ReadStandings(Microsoft.Data.Sqlite.SqliteConnection connection, string scope, (string, object)[] p)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            WITH games AS (
                SELECT m.HomeTeamName AS team, m.HomeScore AS gf, m.AwayScore AS ga FROM Matches m WHERE {scope}
                UNION ALL
                SELECT m.AwayTeamName, m.AwayScore, m.HomeScore FROM Matches m WHERE {scope}
            )
            SELECT team, COUNT(*), SUM(gf > ga), SUM(gf = ga), SUM(gf < ga), SUM(gf), SUM(ga),
                   SUM(CASE WHEN gf > ga THEN 3 WHEN gf = ga THEN 1 ELSE 0 END) AS pts
            FROM games GROUP BY team
            ORDER BY pts DESC, SUM(gf) - SUM(ga) DESC, SUM(gf) DESC, team;
            """;
        foreach (var (name, value) in p) command.Parameters.AddWithValue(name, value);
        using var r = command.ExecuteReader();
        var rows = new List<StandingRow>();
        while (r.Read())
            rows.Add(new StandingRow(rows.Count + 1, r.GetString(0), r.GetInt32(1), r.GetInt32(2), r.GetInt32(3), r.GetInt32(4),
                r.GetInt32(5), r.GetInt32(6), r.GetInt32(7)));
        return rows;
    }

    private static IReadOnlyList<LeaderRow> Leaders(Microsoft.Data.Sqlite.SqliteConnection connection, string sql, (string, object)[] p,
        Func<Microsoft.Data.Sqlite.SqliteDataReader, (string Value, string Detail)> format)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in p) command.Parameters.AddWithValue(name, value);
        using var r = command.ExecuteReader();
        var rows = new List<LeaderRow>();
        while (r.Read())
        {
            var (value, detail) = format(r);
            rows.Add(new LeaderRow(rows.Count + 1, r.GetString(0), r.IsDBNull(1) ? string.Empty : r.GetString(1), value, detail));
        }
        return rows;
    }
}

/// <summary>Transforme une analyse de compétition en texte compact pour l'IA.</summary>
public static class CompetitionDigestBuilder
{
    public static IReadOnlyList<Services.AI.Football.CompetitionDigest> BuildAll(CompetitionAnalysisService service)
    {
        var digests = new List<Services.AI.Football.CompetitionDigest>();
        foreach (CompetitionOption option in service.GetCompetitions())
        {
            string? season = service.GetSeasons(option.Id).FirstOrDefault();
            if (season is null) continue;
            digests.Add(Build(option.Name, season, service.Analyze(option.Id, season)));
        }
        return digests;
    }

    public static Services.AI.Football.CompetitionDigest Build(string name, string? season, CompetitionAnalysis a)
    {
        var sb = new System.Text.StringBuilder();
        var o = a.Overview;
        sb.AppendLine(CultureInfo.InvariantCulture, $"Matchs {o.Matches} | buts {o.Goals} ({o.GoalsPerMatch:0.00}/match) | victoires domicile {o.HomeWins}, nuls {o.Draws}, victoires extérieur {o.AwayWins} | jaunes {o.YellowCards}, rouges {o.RedCards}");
        if (a.Standings.Count > 0)
        {
            sb.AppendLine("Classement : rang|équipe|J|G|N|P|bp|bc|pts");
            foreach (StandingRow s in a.Standings)
                sb.AppendLine(CultureInfo.InvariantCulture, $"{s.Rank}|{s.Team}|{s.Played}|{s.Won}|{s.Drawn}|{s.Lost}|{s.GoalsFor}|{s.GoalsAgainst}|{s.Points}");
        }
        void Leaders(string title, IReadOnlyList<LeaderRow> rows)
        {
            if (rows.Count == 0) return;
            sb.AppendLine(title + " : " + string.Join("; ", rows.Take(10).Select(r => $"{r.PlayerName} ({r.Team}) {r.Value}")));
        }
        Leaders("Buteurs", a.TopScorers);
        Leaders("Passeurs", a.TopAssists);
        Leaders("Meilleures notes", a.BestRatings);
        Leaders("Gardiens", a.Goalkeepers);
        Leaders("Cartons jaunes", a.YellowCards);
        return new Services.AI.Football.CompetitionDigest(name, season ?? "toutes saisons", sb.ToString());
    }
}
