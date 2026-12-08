using System.Globalization;
using Carreer_manager.Data;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Development;

public sealed record DemoContentReport(int PlayersAdded, int MatchesAdded, int EventsAdded, int RatingsAdded, int VideosAdded, int MinSquadSize);

/// <summary>
/// Complète la base de démonstration : effectifs d'au moins 18 joueurs par club,
/// deux saisons terminées (matchs, événements, performances, notes), accords Manager-Scout,
/// joueurs amateurs et contenus à valider. Idempotent : ne recrée pas ce qui existe déjà.
/// Tous les joueurs générés sont fictifs.
/// </summary>
public sealed class DemoContentSeeder
{
    public const int MinimumSquadSize = 18;
    public static readonly string[] SeededSeasons = { "2024/2025", "2025/2026" };
    public const string AmateurEmail = "amateur@career-manager.test";
    public const string PendingPlayerEmail = "semipro@career-manager.test";

    private static readonly (string Position, int Count)[] SquadTemplate =
    {
        ("Gardien", 2), ("Défenseur", 7), ("Milieu défensif", 3), ("Milieu offensif", 3), ("Attaquant", 5)
    };

    private static readonly string[] FirstNames =
    {
        "Adrien", "Bastien", "Cédric", "Damien", "Elias", "Florian", "Gabin", "Hamza", "Ilyes", "Jules", "Kylian", "Loris",
        "Mathis", "Nolan", "Oscar", "Pablo", "Quentin", "Rayan", "Samuel", "Timéo", "Ugo", "Valentin", "Wassim", "Yanis",
        "Zackary", "Aaron", "Benji", "Callum", "Dylan", "Ethan", "Finn", "George", "Harvey", "Isaac", "Jayden", "Kieran",
        "Liam", "Mason", "Noah", "Owen", "Riley", "Theo", "Tyler", "Mateo", "Diego", "Iker", "Joao", "Rafael", "Moussa",
        "Ibrahima", "Cheikh", "Kofi", "Kwame", "Youssef", "Anis", "Luca", "Marco", "Nico", "Tomas", "Jonas", "Emil", "Sven"
    };

    private static readonly string[] LastNames =
    {
        "Arnaud", "Barbier", "Carpentier", "Delmas", "Etienne", "Fabre", "Gauthier", "Hamon", "Joly", "Lacroix", "Marchal",
        "Noël", "Olivier", "Perrin", "Renaud", "Schmitt", "Tessier", "Vidal", "Weber", "Aubert", "Benoît", "Collin",
        "Ashford", "Bramley", "Calloway", "Dunmore", "Ellison", "Fairbanks", "Greaves", "Holloway", "Kingsley", "Lockwood",
        "Merrick", "Northcott", "Pemberton", "Radcliffe", "Sutherland", "Thornton", "Whitmore", "Yardley", "Alvarez",
        "Bermúdez", "Castaño", "Duarte", "Escobedo", "Ferreira", "Galván", "Herrera", "Iglesias", "Lozano", "Medina",
        "Navarro", "Ortega", "Pacheco", "Quintero", "Rosales", "Salcedo", "Diallo", "Keita", "Traoré", "Mensah", "Osei",
        "Boateng", "Ndiaye", "Kamara", "Sissoko", "Bakayoko", "Lindqvist", "Halvorsen", "Brandt", "Novak", "Kovač", "Moretti"
    };

    private readonly DatabaseConnectionFactory _factory;
    private readonly Random _random = new(2026);

    public DemoContentSeeder(DatabaseConnectionFactory factory) => _factory = factory;

    public DemoContentReport Run(string videoDirectory, string? passwordHash)
    {
        using var connection = _factory.CreateOpenConnection();
        using var tx = connection.BeginTransaction();
        int players = EnsureSquads(connection, tx);
        var (matches, events, ratings) = EnsureSeasons(connection, tx);
        EnsureScoutingDemo(connection, tx);
        if (passwordHash is not null) EnsureAmateurDemo(connection, tx, passwordHash);
        int videos = EnsureVideos(connection, tx, videoDirectory);
        tx.Commit();
        long minSquad = Scalar<long>(connection, null,
            "SELECT COALESCE(MIN(n), 0) FROM (SELECT COUNT(p.Id) n FROM Clubs c LEFT JOIN Players p ON p.ClubId=c.Id AND p.Status <> 2 GROUP BY c.Id);");
        return new DemoContentReport(players, matches, events, ratings, videos, (int)minSquad);
    }

    // ---------------- Effectifs ----------------

    private int EnsureSquads(SqliteConnection c, SqliteTransaction tx)
    {
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = Cmd(c, tx, "SELECT FullName FROM Players;"))
        using (var r = cmd.ExecuteReader()) while (r.Read()) used.Add(r.GetString(0));

        var clubs = new List<(string Id, string Name)>();
        using (var cmd = Cmd(c, tx, "SELECT Id, Name FROM Clubs ORDER BY Name;"))
        using (var r = cmd.ExecuteReader()) while (r.Read()) clubs.Add((r.GetString(0), r.GetString(1)));

        int added = 0;
        foreach (var club in clubs)
        {
            var counts = new Dictionary<string, int>();
            using (var cmd = Cmd(c, tx, "SELECT PrimaryPosition, COUNT(*) FROM Players WHERE ClubId=$c AND Status <> 2 GROUP BY PrimaryPosition;", ("$c", club.Id)))
            using (var r = cmd.ExecuteReader()) while (r.Read()) counts[CodeFor(r.GetString(0))] = counts.GetValueOrDefault(CodeFor(r.GetString(0))) + r.GetInt32(1);

            foreach (var (position, count) in SquadTemplate)
            {
                int have = counts.GetValueOrDefault(CodeFor(position));
                for (int i = have; i < count; i++)
                {
                    string name = NewName(used);
                    var birth = new DateOnly(1994 + _random.Next(0, 13), 1 + _random.Next(12), 1 + _random.Next(28));
                    Exec(c, tx, """
                        INSERT INTO Players(Id, ClubId, FullName, BirthDate, PrimaryPosition, StrongFoot, CurrentClub, Status, Level)
                        VALUES($id, $club, $name, $birth, $pos, $foot, $clubName, 1, 0);
                        """, ("$id", Guid.NewGuid().ToString("D")), ("$club", club.Id), ("$name", name),
                        ("$birth", birth.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)), ("$pos", position),
                        ("$foot", _random.NextDouble() < 0.75 ? "Right" : "Left"), ("$clubName", club.Name));
                    added++;
                }
            }
        }
        return added;
    }

    private string NewName(HashSet<string> used)
    {
        for (int attempt = 0; attempt < 10_000; attempt++)
        {
            string name = $"{FirstNames[_random.Next(FirstNames.Length)]} {LastNames[_random.Next(LastNames.Length)]}";
            if (used.Add(name)) return name;
        }
        throw new InvalidOperationException("Impossible de générer un nom unique.");
    }

    // ---------------- Saisons ----------------

    private sealed record SquadPlayer(string Id, string Name, string Code);
    private sealed record Club(string Id, string Name, string City, double Strength, List<SquadPlayer> Squad);

    private (int Matches, int Events, int Ratings) EnsureSeasons(SqliteConnection c, SqliteTransaction tx)
    {
        string leagueId = Scalar<string>(c, tx, "SELECT Id FROM Leagues ORDER BY Name LIMIT 1;")
            ?? throw new InvalidOperationException("Aucune ligue dans la base de démonstration.");
        string authorId = Scalar<string>(c, tx, "SELECT Id FROM Users WHERE Email='videoanalyst@career-manager.test' COLLATE NOCASE;")
            ?? Scalar<string>(c, tx, "SELECT Id FROM Users WHERE Email='manager@career-manager.test' COLLATE NOCASE;")
            ?? throw new InvalidOperationException("Compte auteur des notes introuvable.");
        long authorLegacyRole = Scalar<long>(c, tx, "SELECT Role FROM Users WHERE Id=$id;", ("$id", authorId));
        if (authorLegacyRole < 0) authorLegacyRole = 1;

        var clubs = new List<Club>();
        using (var cmd = Cmd(c, tx, "SELECT Id, Name, City FROM Clubs ORDER BY Name;"))
        using (var r = cmd.ExecuteReader())
            while (r.Read()) clubs.Add(new Club(r.GetString(0), r.GetString(1), r.GetString(2), 0.7 + _random.NextDouble() * 0.9, new()));
        foreach (var club in clubs)
        {
            using var cmd = Cmd(c, tx, "SELECT Id, FullName, PrimaryPosition FROM Players WHERE ClubId=$c AND Status <> 2 ORDER BY FullName;", ("$c", club.Id));
            using var r = cmd.ExecuteReader();
            while (r.Read()) club.Squad.Add(new SquadPlayer(r.GetString(0), r.GetString(1), CodeFor(r.GetString(2))));
        }

        int matches = 0, events = 0, ratings = 0;
        for (int s = 0; s < SeededSeasons.Length; s++)
        {
            string season = SeededSeasons[s];
            if (Scalar<long>(c, tx, "SELECT COUNT(*) FROM Matches m JOIN Competitions co ON co.Id = m.CompetitionId WHERE co.LeagueId=$l AND m.Season=$s;", ("$l", leagueId), ("$s", season)) > 0)
                continue;
            string competitionId = EnsureCompetitionRow(c, tx, leagueId, season, clubs);
            int startYear = int.Parse(season[..4], CultureInfo.InvariantCulture);
            var kickoff0 = new DateTimeOffset(startYear, 8, 16, 15, 0, 0, TimeSpan.Zero);
            var rounds = RoundRobin(clubs.Count);
            for (int round = 0; round < rounds.Count; round++)
            {
                foreach (var (a, b) in rounds[round])
                {
                    bool swap = (round + s) % 2 == 1;
                    var home = clubs[swap ? b : a];
                    var away = clubs[swap ? a : b];
                    var kickoff = kickoff0.AddDays(7 * round + _random.Next(0, 3)).AddHours(_random.Next(0, 3) * 2.5);
                    var (e, rt) = SeedMatch(c, tx, competitionId, season, round + 1, home, away, kickoff, authorId, authorLegacyRole);
                    matches++; events += e; ratings += rt;
                }
            }
        }
        return (matches, events, ratings);
    }

    /// <summary>Retourne la compétition (ligue + saison) des matchs, en la créant au besoin.</summary>
    private static string EnsureCompetitionRow(SqliteConnection c, SqliteTransaction tx, string leagueId, string season, List<Club> clubs)
    {
        string? existing = Scalar<string>(c, tx, "SELECT Id FROM Competitions WHERE LeagueId=$l AND Season=$s ORDER BY Id LIMIT 1;", ("$l", leagueId), ("$s", season));
        if (existing is not null)
        {
            foreach (var club in clubs)
                Exec(c, tx, "INSERT OR IGNORE INTO CompetitionClubs(CompetitionId, ClubId) VALUES($c, $club);", ("$c", existing), ("$club", club.Id));
            return existing;
        }
        string id = Guid.NewGuid().ToString("D");
        int y = int.Parse(season[..4], CultureInfo.InvariantCulture);
        Exec(c, tx, """
            INSERT INTO Competitions(Id, LeagueId, Name, Season, Type, Country, StartDate, EndDate, IsActive)
            SELECT $id, Id, Name, $season, 0, Country, $start, $end, 0 FROM Leagues WHERE Id=$l;
            """, ("$id", id), ("$season", season), ("$start", $"{y}-08-01"), ("$end", $"{y + 1}-05-31"), ("$l", leagueId));
        foreach (var club in clubs)
            Exec(c, tx, "INSERT OR IGNORE INTO CompetitionClubs(CompetitionId, ClubId) VALUES($c, $club);", ("$c", id), ("$club", club.Id));
        return id;
    }

    private static List<List<(int, int)>> RoundRobin(int n)
    {
        var teams = Enumerable.Range(0, n).ToList();
        var rounds = new List<List<(int, int)>>();
        for (int round = 0; round < n - 1; round++)
        {
            var pairs = new List<(int, int)>();
            for (int i = 0; i < n / 2; i++) pairs.Add((teams[i], teams[n - 1 - i]));
            rounds.Add(pairs);
            int last = teams[^1];
            teams.RemoveAt(n - 1);
            teams.Insert(1, last);
        }
        return rounds;
    }

    private (int Events, int Ratings) SeedMatch(SqliteConnection c, SqliteTransaction tx, string competitionId, string season, int round,
        Club home, Club away, DateTimeOffset kickoff, string authorId, long authorRole)
    {
        string matchId = Guid.NewGuid().ToString("D");
        int homeGoals = Poisson(1.25 * home.Strength / away.Strength + 0.25);
        int awayGoals = Poisson(1.05 * away.Strength / home.Strength);
        string now = kickoff.AddHours(2).ToString("O", CultureInfo.InvariantCulture);
        Exec(c, tx, """
            INSERT INTO Matches(Id, CompetitionId, Season, Round, HomeClubId, AwayClubId, HomeTeamName, AwayTeamName, KickoffAt,
                Stadium, Status, HomeScore, AwayScore, HomeFormation, AwayFormation, Notes, CreatedAt, UpdatedAt)
            VALUES($id, $l, $season, $round, $h, $a, $hn, $an, $k, $stadium, 2, $hs, $as, '4-3-3', '4-3-3', '', $now, $now);
            """, ("$id", matchId), ("$l", competitionId), ("$season", season), ("$round", $"Journée {round}"), ("$h", home.Id), ("$a", away.Id),
            ("$hn", home.Name), ("$an", away.Name), ("$k", kickoff.ToString("O", CultureInfo.InvariantCulture)),
            ("$stadium", string.IsNullOrWhiteSpace(home.City) ? string.Empty : $"Stade de {home.City}"), ("$hs", homeGoals), ("$as", awayGoals), ("$now", now));

        var lineups = new[] { PickLineup(home), PickLineup(away) };
        var stats = new[] { new Dictionary<string, int[]>(), new Dictionary<string, int[]>() };
        var events = new List<(int Minute, int Type, int? Side, string? Player, string? Related, string Text)>
        {
            (0, 0, null, null, null, "Coup d'envoi"), (45, 1, null, null, null, "Mi-temps"), (90, 3, null, null, null, "Fin du match")
        };

        for (int side = 0; side < 2; side++)
        {
            var (starters, subs) = lineups[side];
            var onPitch = starters.Concat(subs).ToList();
            int goals = side == 0 ? homeGoals : awayGoals;
            for (int g = 0; g < goals; g++)
            {
                var scorer = Weighted(onPitch.Where(p => p.Code != "GK").ToList(), p => p.Code switch { "ST" => 6, "CM" => 3, "DM" => 1.2, _ => 0.8 });
                bool penalty = _random.NextDouble() < 0.1;
                SquadPlayer? assister = null;
                if (!penalty && _random.NextDouble() < 0.78)
                    assister = Weighted(onPitch.Where(p => p.Id != scorer.Id).ToList(), p => p.Code switch { "CM" => 5, "ST" => 3, "DM" => 2, "CB" => 1.2, _ => 0.2 });
                Bump(stats[side], scorer.Id, 0);
                if (assister is not null) Bump(stats[side], assister.Id, 1);
                events.Add((1 + _random.Next(90), penalty ? 6 : 4, side, scorer.Id, assister?.Id,
                    penalty ? $"But sur penalty de {scorer.Name}" : assister is null ? $"But de {scorer.Name}" : $"But de {scorer.Name}, passe de {assister.Name}"));
            }
            int yellows = Poisson(1.7);
            var booked = new HashSet<string>();
            for (int y = 0; y < yellows; y++)
            {
                var player = Weighted(starters, p => p.Code switch { "CB" => 3, "DM" => 3, "CM" => 2, "ST" => 1.5, _ => 0.3 });
                if (!booked.Add(player.Id))
                {
                    if (_random.NextDouble() < 0.5)
                        events.Add((60 + _random.Next(30), 9, side, player.Id, null, $"Second carton jaune pour {player.Name}"));
                    continue;
                }
                events.Add((5 + _random.Next(85), 8, side, player.Id, null, $"Carton jaune pour {player.Name}"));
            }
            if (_random.NextDouble() < 0.06)
            {
                var player = Weighted(starters, p => p.Code switch { "CB" => 3, "DM" => 2, _ => 1 });
                events.Add((20 + _random.Next(70), 10, side, player.Id, null, $"Carton rouge direct pour {player.Name}"));
            }
            foreach (var sub in subs)
            {
                var off = starters[1 + _random.Next(starters.Count - 1)];
                events.Add((60 + _random.Next(25), 11, side, sub.Id, off.Id, $"Remplacement : {sub.Name} remplace {off.Name}"));
            }
        }

        int seq = 0;
        foreach (var e in events.OrderBy(e => e.Minute).ThenBy(e => e.Type == 0 ? -1 : e.Type == 3 ? 99 : e.Type))
        {
            Exec(c, tx, """
                INSERT INTO MatchEvents(Id, MatchId, Type, Side, PlayerId, RelatedPlayerId, Minute, AddedTime, Sequence, Description, CreatedAt)
                VALUES($id, $m, $t, $side, $p, $r, $min, 0, $seq, $d, $now);
                """, ("$id", Guid.NewGuid().ToString("D")), ("$m", matchId), ("$t", e.Type), ("$side", (object?)e.Side ?? DBNull.Value),
                ("$p", (object?)e.Player ?? DBNull.Value), ("$r", (object?)e.Related ?? DBNull.Value), ("$min", e.Minute), ("$seq", ++seq),
                ("$d", e.Text), ("$now", now));
        }

        int ratings = 0;
        for (int side = 0; side < 2; side++)
        {
            var (starters, subs) = lineups[side];
            var opponent = side == 0 ? away : home;
            int conceded = side == 0 ? awayGoals : homeGoals;
            bool won = side == 0 ? homeGoals > awayGoals : awayGoals > homeGoals;
            int shirt = 1;
            foreach (var (player, starter) in starters.Select(p => (p, true)).Concat(subs.Select(p => (p, false))))
            {
                int minutes = starter ? (player.Code != "GK" && _random.NextDouble() < 0.15 ? 60 + _random.Next(25) : 90) : 10 + _random.Next(25);
                stats[side].TryGetValue(player.Id, out int[]? ga);
                int goals = ga?[0] ?? 0, assists = ga?[1] ?? 0;
                int attempted = player.Code switch { "GK" => 25, "CB" => 55, "DM" => 60, "CM" => 50, _ => 25 } * minutes / 90 + _random.Next(10);
                int completed = (int)(attempted * (0.72 + _random.NextDouble() * 0.2));
                int shots = player.Code switch { "ST" => _random.Next(1, 5), "CM" => _random.Next(0, 3), "GK" => 0, _ => _random.Next(0, 2) } + goals;
                int onTarget = Math.Min(shots, goals + _random.Next(0, 2));
                int tackles = player.Code switch { "CB" => _random.Next(1, 5), "DM" => _random.Next(2, 6), "GK" => 0, _ => _random.Next(0, 3) };
                int interceptions = player.Code switch { "CB" => _random.Next(1, 5), "DM" => _random.Next(1, 4), _ => _random.Next(0, 2) };
                int duels = tackles + _random.Next(2, 9);
                Exec(c, tx, """
                    INSERT INTO MatchPerformances(Id, PlayerId, MatchDate, Opponent, MinutesPlayed, Goals, Assists, ProgressivePasses, ExpectedGoals,
                        DistanceKm, MatchId, TeamSide, IsStarter, Position, ShirtNumber, Shots, ShotsOnTarget, PassesCompleted, PassesAttempted,
                        Interceptions, Tackles, DuelsWon, DuelsTotal, HasExpectedGoals, HasDistance)
                    VALUES($id, $p, $date, $opp, $min, $g, $a, $prog, $xg, $dist, $m, $side, $starter, $pos, $shirt, $shots, $sot, $pc, $pa,
                        $int, $tk, $dw, $dt, 1, 1);
                    """, ("$id", Guid.NewGuid().ToString("D")), ("$p", player.Id), ("$date", kickoff.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
                    ("$opp", opponent.Name), ("$min", minutes), ("$g", goals), ("$a", assists), ("$prog", _random.Next(0, 9)),
                    ("$xg", Math.Round(shots * (0.08 + _random.NextDouble() * 0.12), 2)),
                    ("$dist", Math.Round(minutes / 90.0 * (player.Code == "GK" ? 5.2 : 9.5 + _random.NextDouble() * 2.5), 1)),
                    ("$m", matchId), ("$side", side), ("$starter", starter ? 1 : 0), ("$pos", player.Code), ("$shirt", shirt++),
                    ("$shots", shots), ("$sot", onTarget), ("$pc", completed), ("$pa", attempted), ("$int", interceptions), ("$tk", tackles),
                    ("$dw", Math.Min(duels, tackles + _random.Next(0, 5))), ("$dt", duels));

                if (minutes < 30) continue;
                double baseline = 6.0 + (won ? 0.5 : 0) + goals * 0.9 + assists * 0.6
                    + (player.Code == "GK" ? (conceded == 0 ? 0.8 : -0.3 * conceded) : 0)
                    + (_random.NextDouble() - 0.5) * 1.6;
                double Crit() => Math.Clamp(Math.Round(baseline + (_random.NextDouble() - 0.5) * 1.4, 1), 3, 10);
                double t = Crit(), ta = Crit(), ph = Crit(), me = Crit(), co = Crit();
                double overall = Math.Round(t * 0.25 + ta * 0.2 + ph * 0.2 + me * 0.15 + co * 0.2, 2);
                Exec(c, tx, """
                    INSERT INTO PlayerMatchRatings(Id, MatchId, PlayerId, AuthorId, AuthorRole, EvaluatedAt, Technical, Tactical, Physical, Mental,
                        Collective, Overall, OverallMethod, Comment, Observations)
                    VALUES($id, $m, $p, $a, $role, $at, $t, $ta, $ph, $me, $co, $o, 0, '', '');
                    """, ("$id", Guid.NewGuid().ToString("D")), ("$m", matchId), ("$p", player.Id), ("$a", authorId), ("$role", authorRole),
                    ("$at", kickoff.AddHours(20).ToString("O", CultureInfo.InvariantCulture)), ("$t", t), ("$ta", ta), ("$ph", ph), ("$me", me),
                    ("$co", co), ("$o", Math.Clamp(overall, 0, 10)));
                ratings++;
            }
        }
        return (events.Count, ratings);
    }

    private (List<SquadPlayer> Starters, List<SquadPlayer> Subs) PickLineup(Club club)
    {
        var byCode = club.Squad.GroupBy(p => p.Code).ToDictionary(g => g.Key, g => g.OrderBy(_ => _random.Next()).ToList());
        List<SquadPlayer> Take(string code, int n) => byCode.TryGetValue(code, out var list) ? list.Take(n).ToList() : new();
        var keepers = byCode.TryGetValue("GK", out var gk) ? gk.OrderBy(p => p.Name).ToList() : new();
        var starters = new List<SquadPlayer>();
        if (keepers.Count > 0) starters.Add(_random.NextDouble() < 0.85 ? keepers[0] : keepers[^1]);
        starters.AddRange(Take("CB", 4));
        starters.AddRange(Take("DM", 1));
        starters.AddRange(Take("CM", 2));
        starters.AddRange(Take("ST", 3));
        var bench = club.Squad.Where(p => p.Code != "GK" && !starters.Contains(p)).OrderBy(_ => _random.Next()).Take(3).ToList();
        return (starters, bench);
    }

    private static string CodeFor(string position) => position.Trim().ToLowerInvariant() switch
    {
        "gardien" => "GK",
        "défenseur" or "defenseur" => "CB",
        "milieu défensif" or "milieu defensif" => "DM",
        "milieu offensif" or "milieu" => "CM",
        _ => "ST"
    };

    // ---------------- Vidéos ----------------

    /// <summary>Référence les fichiers &lt;PlayerId&gt;__&lt;titre&gt;.mp4 du dossier vidéo de démo.
    /// Un titre contenant « [en attente] » est créé en attente de modération.</summary>
    private int EnsureVideos(SqliteConnection c, SqliteTransaction tx, string videoDirectory)
    {
        // Le dossier vidéo est <dossier média>\Videos : les chemins sont enregistrés relativement
        // au dossier média, pour que la base reste valable sur un autre PC.
        string mediaRoot = Path.GetDirectoryName(Path.GetFullPath(videoDirectory)) ?? videoDirectory;
        MoveLegacyVideos(c, tx, videoDirectory, mediaRoot);
        if (!Directory.Exists(videoDirectory)) return 0;
        int added = 0;
        foreach (string absolute in Directory.GetFiles(videoDirectory, "*.mp4").OrderBy(f => f))
        {
            string file = Path.GetRelativePath(mediaRoot, absolute);
            string name = Path.GetFileNameWithoutExtension(file);
            int sep = name.IndexOf("__", StringComparison.Ordinal);
            if (sep <= 0 || !Guid.TryParse(name[..sep], out Guid playerId)) continue;
            if (Scalar<long>(c, tx, "SELECT COUNT(*) FROM PlayerMedia WHERE FilePath=$f OR FilePath=$abs;", ("$f", file), ("$abs", absolute)) > 0) continue;
            string? submitter = Scalar<string>(c, tx, "SELECT SubmittedByUserId FROM Players WHERE Id=$p;", ("$p", playerId.ToString("D")));
            if (Scalar<long>(c, tx, "SELECT COUNT(*) FROM Players WHERE Id=$p;", ("$p", playerId.ToString("D"))) == 0) continue;
            string title = name[(sep + 2)..].Replace('_', ' ');
            bool pending = title.Contains("[en attente]", StringComparison.OrdinalIgnoreCase);
            title = title.Replace("[en attente]", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            Exec(c, tx, """
                INSERT INTO PlayerMedia(Id, PlayerId, FilePath, MediaType, Description, AddedAt, Status, SubmittedByUserId, Title)
                VALUES($id, $p, $f, 1, $d, $at, $s, $u, $t);
                """, ("$id", Guid.NewGuid().ToString("D")), ("$p", playerId.ToString("D")), ("$f", file),
                ("$d", "Vidéo de démonstration générée pour Career Manager."),
                ("$at", DateTimeOffset.UtcNow.AddDays(-_random.Next(1, 120)).ToString("O", CultureInfo.InvariantCulture)),
                ("$s", pending ? 0 : 1), ("$u", (object?)submitter ?? DBNull.Value), ("$t", title));
            added++;
        }
        return added;
    }

    /// <summary>
    /// Reprend les vidéos de démo de l'ancien dossier « Videos » (à côté de la base) :
    /// déplacement vers Media\Videos et conversion des chemins absolus en chemins relatifs.
    /// </summary>
    private static void MoveLegacyVideos(SqliteConnection c, SqliteTransaction tx, string videoDirectory, string mediaRoot)
    {
        string legacyDirectory = Path.Combine(Path.GetDirectoryName(mediaRoot) ?? ".", "Videos");
        if (string.Equals(Path.GetFullPath(legacyDirectory), Path.GetFullPath(videoDirectory), StringComparison.OrdinalIgnoreCase))
            return;

        if (Directory.Exists(legacyDirectory))
        {
            Directory.CreateDirectory(videoDirectory);
            foreach (string file in Directory.GetFiles(legacyDirectory, "*.mp4"))
            {
                string target = Path.Combine(videoDirectory, Path.GetFileName(file));
                if (!File.Exists(target)) File.Move(file, target);
            }
        }

        var rows = new List<(string Id, string Path)>();
        using (var cmd = Cmd(c, tx, "SELECT Id, FilePath FROM PlayerMedia;"))
        using (var r = cmd.ExecuteReader())
            while (r.Read()) rows.Add((r.GetString(0), r.GetString(1)));
        string legacyPrefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(legacyDirectory)) + Path.DirectorySeparatorChar;
        foreach (var (id, path) in rows)
        {
            if (!Path.IsPathRooted(path)) continue;
            string full = Path.GetFullPath(path);
            if (!full.StartsWith(legacyPrefix, StringComparison.OrdinalIgnoreCase)) continue;
            string moved = Path.Combine(videoDirectory, Path.GetFileName(full));
            Exec(c, tx, "UPDATE PlayerMedia SET FilePath=$f WHERE Id=$id;", ("$f", Path.GetRelativePath(mediaRoot, moved)), ("$id", id));
        }
    }

    // ---------------- Scouting ----------------

    private void EnsureScoutingDemo(SqliteConnection c, SqliteTransaction tx)
    {
        string? manager = Scalar<string>(c, tx, "SELECT Id FROM Users WHERE Email='manager@career-manager.test' COLLATE NOCASE;");
        string? scout = Scalar<string>(c, tx, "SELECT Id FROM Users WHERE Email='scout@career-manager.test' COLLATE NOCASE;");
        string? elcholo = Scalar<string>(c, tx, "SELECT Id FROM Users WHERE Email='elcholo@gmail.com' COLLATE NOCASE;");
        if (manager is null || scout is null) return;
        if (Scalar<long>(c, tx, "SELECT COUNT(*) FROM ScoutEngagements;") > 0) return;

        string engagement = Guid.NewGuid().ToString("D");
        string created = DateTimeOffset.UtcNow.AddDays(-40).ToString("O", CultureInfo.InvariantCulture);
        Exec(c, tx, """
            INSERT INTO ScoutEngagements(Id, ManagerId, ScoutId, Mission, ContractTerms, WhatsAppContact, Status, CreatedAt, RespondedAt)
            VALUES($id, $m, $s, $mission, $terms, '', 1, $created, $created);
            """, ("$id", engagement), ("$m", manager), ("$s", scout),
            ("$mission", "Repérer un milieu récupérateur et un attaquant de profondeur en Premier League."),
            ("$terms", "Forfait mensuel + prime par recrutement, négociés sur WhatsApp."), ("$created", created));
        if (elcholo is not null)
            Exec(c, tx, """
                INSERT INTO ScoutEngagements(Id, ManagerId, ScoutId, Mission, ContractTerms, WhatsAppContact, Status, CreatedAt)
                VALUES($id, $m, $s, $mission, $terms, '', 0, $created);
                """, ("$id", Guid.NewGuid().ToString("D")), ("$m", elcholo), ("$s", scout),
                ("$mission", "Suivre les jeunes défenseurs centraux gauchers."), ("$terms", "À discuter sur WhatsApp."),
                ("$created", DateTimeOffset.UtcNow.AddDays(-2).ToString("O", CultureInfo.InvariantCulture)));

        string? target = Scalar<string>(c, tx, """
            SELECT p.Id FROM Players p JOIN MatchPerformances mp ON mp.PlayerId = p.Id
            WHERE p.PrimaryPosition = 'Milieu défensif' GROUP BY p.Id ORDER BY SUM(mp.Tackles) DESC LIMIT 1;
            """);
        if (target is null) return;
        string sent = DateTimeOffset.UtcNow.AddDays(-5).ToString("O", CultureInfo.InvariantCulture);
        Exec(c, tx, """
            INSERT INTO ScoutingReports(Id, PlayerId, AuthorId, CreatedAt, TechnicalRating, TacticalRating, PhysicalRating, MentalRating,
                QualitativeNotes, EngagementId, ManagerId, Title, Strengths, Weaknesses, VideoAnalysis, StatsSnapshot, Verdict, ReportStatus, SentAt)
            VALUES($id, $p, $a, $created, 7, 8, 8, 7, $summary, $e, $m, $title, $str, $weak, $video, $stats, 0, 1, $sent);
            """, ("$id", Guid.NewGuid().ToString("D")), ("$p", target), ("$a", scout), ("$created", sent), ("$e", engagement), ("$m", manager),
            ("$title", "Récupérateur fiable, prêt pour un rôle de titulaire"),
            ("$summary", "Profil sérieux et régulier. Je recommande de lancer une approche cet été : il correspond à notre besoin de densité au milieu."),
            ("$str", "Lecture du jeu, volume de tacles, sobriété à la relance."),
            ("$weak", "Peu de projection vers l'avant ; jeu long parfois imprécis."),
            ("$video", "Sur les trois derniers matchs visionnés : bon placement entre les lignes, couvre bien ses latéraux."),
            ("$stats", "Statistiques importées depuis Career Manager lors de la rédaction."), ("$sent", sent));
    }

    // ---------------- Joueurs amateurs ----------------

    private static void EnsureAmateurDemo(SqliteConnection c, SqliteTransaction tx, string passwordHash)
    {
        if (Scalar<long>(c, tx, "SELECT COUNT(*) FROM Users WHERE Email=$e COLLATE NOCASE;", ("$e", AmateurEmail)) == 0)
        {
            string userId = Guid.NewGuid().ToString("D"), playerId = Guid.NewGuid().ToString("D");
            AddPlayerWithAccount(c, tx, userId, playerId, "Sacha Morel", AmateurEmail, "US Ris-Orangis", "Attaquant", 2, verified: true, passwordHash);
            AddSubmittedMatch(c, tx, playerId, userId, "Régional 2", "US Ris-Orangis", "FC Évry", 3, 1, -21, 90, 2, 0, 1);
            AddSubmittedMatch(c, tx, playerId, userId, "Régional 2", "AS Corbeil", "US Ris-Orangis", 0, 2, -14, 85, 1, 1, 1);
            AddSubmittedMatch(c, tx, playerId, userId, "Coupe de l'Essonne", "US Ris-Orangis", "Stade Brétigny", 2, 2, -6, 90, 1, 0, 0);
        }
        if (Scalar<long>(c, tx, "SELECT COUNT(*) FROM Users WHERE Email=$e COLLATE NOCASE;", ("$e", PendingPlayerEmail)) == 0)
        {
            AddPlayerWithAccount(c, tx, Guid.NewGuid().ToString("D"), Guid.NewGuid().ToString("D"), "Inès Carvalho", PendingPlayerEmail,
                "FC Fleury 91", "Milieu offensif", 1, verified: false, passwordHash);
        }
    }

    private static void AddPlayerWithAccount(SqliteConnection c, SqliteTransaction tx, string userId, string playerId, string name, string email,
        string club, string position, int level, bool verified, string passwordHash)
    {
        Exec(c, tx, """
            INSERT INTO Players(Id, ClubId, FullName, BirthDate, PrimaryPosition, StrongFoot, CurrentClub, Status, Level, SubmittedByUserId)
            VALUES($id, NULL, $name, '2003-04-12', $pos, 'Right', $club, $status, $level, NULL);
            """, ("$id", playerId), ("$name", name), ("$pos", position), ("$club", club), ("$status", verified ? 1 : 0), ("$level", level));
        Exec(c, tx, """
            INSERT INTO Users(Id, OrganizationId, LinkedPlayerId, FullName, Email, PasswordHash, Role, M3Role, Status, IsActive, CreatedAt)
            VALUES($id, NULL, $p, $name, $email, $hash, 3, 0, $status, $active, $created);
            """, ("$id", userId), ("$p", playerId), ("$name", name), ("$email", email), ("$hash", passwordHash),
            ("$status", verified ? 1 : 0), ("$active", verified ? 1 : 0),
            ("$created", DateTimeOffset.UtcNow.AddDays(verified ? -30 : -1).ToString("O", CultureInfo.InvariantCulture)));
        // Joueur et compte se référencent mutuellement : l'auteur est renseigné une fois le compte créé
        // (les liens sont contrôlés immédiatement par les déclencheurs de la migration 8).
        Exec(c, tx, "UPDATE Players SET SubmittedByUserId=$user WHERE Id=$id;", ("$user", userId), ("$id", playerId));
    }

    private static void AddSubmittedMatch(SqliteConnection c, SqliteTransaction tx, string playerId, string userId, string competition,
        string home, string away, int hs, int aws, int daysAgo, int minutes, int goals, int assists, int status)
    {
        Exec(c, tx, """
            INSERT INTO SubmittedMatches(Id, PlayerId, SubmittedByUserId, CompetitionLabel, HomeTeam, AwayTeam, HomeScore, AwayScore, PlayedOn,
                MinutesPlayed, Goals, Assists, Notes, Status, CreatedAt)
            VALUES($id, $p, $u, $comp, $h, $a, $hs, $as, $date, $min, $g, $ast, '', $s, $created);
            """, ("$id", Guid.NewGuid().ToString("D")), ("$p", playerId), ("$u", userId), ("$comp", competition), ("$h", home), ("$a", away),
            ("$hs", hs), ("$as", aws), ("$date", DateTime.Today.AddDays(daysAgo).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)),
            ("$min", minutes), ("$g", goals), ("$ast", assists), ("$s", status),
            ("$created", DateTimeOffset.UtcNow.AddDays(daysAgo + 1).ToString("O", CultureInfo.InvariantCulture)));
    }

    // ---------------- Utilitaires ----------------

    private int Poisson(double lambda)
    {
        double l = Math.Exp(-Math.Max(0.05, lambda)), p = 1;
        int k = 0;
        do { k++; p *= _random.NextDouble(); } while (p > l && k < 9);
        return k - 1;
    }

    private T Weighted<T>(IReadOnlyList<T> items, Func<T, double> weight)
    {
        double total = items.Sum(weight), roll = _random.NextDouble() * total;
        foreach (var item in items)
        {
            roll -= weight(item);
            if (roll <= 0) return item;
        }
        return items[^1];
    }

    private static void Bump(Dictionary<string, int[]> stats, string id, int index)
    {
        if (!stats.TryGetValue(id, out var v)) stats[id] = v = new int[2];
        v[index]++;
    }

    private static SqliteCommand Cmd(SqliteConnection c, SqliteTransaction? tx, string sql, params (string, object)[] p)
    {
        var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (n, v) in p) cmd.Parameters.AddWithValue(n, v);
        return cmd;
    }

    private static int Exec(SqliteConnection c, SqliteTransaction? tx, string sql, params (string, object)[] p)
    {
        using var cmd = Cmd(c, tx, sql, p);
        return cmd.ExecuteNonQuery();
    }

    private static T? Scalar<T>(SqliteConnection c, SqliteTransaction? tx, string sql, params (string, object)[] p)
    {
        using var cmd = Cmd(c, tx, sql, p);
        object? v = cmd.ExecuteScalar();
        return v is null or DBNull ? default : (T)Convert.ChangeType(v, typeof(T), CultureInfo.InvariantCulture);
    }
}
