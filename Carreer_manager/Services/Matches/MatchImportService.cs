using System.Globalization;
using System.Text.Json;
using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.Data.Sqlite;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Import de matchs, statistiques collectives, performances et événements.
/// Mêmes règles de cohérence que la saisie manuelle (MatchRules, PerformanceRules, MatchEventRules).
/// </summary>
public sealed class MatchImportService : IMatchImportService
{
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip
    };

    private readonly IMatchService _matches;
    private readonly IMatchPerformanceRepository _performances;
    private readonly IMatchEventRepository _events;
    private readonly IPlayerRepository _players;
    private readonly IMatchImportWriter _writer;

    public MatchImportService(
        IMatchService matches,
        IMatchPerformanceRepository performances,
        IMatchEventRepository events,
        IPlayerRepository players,
        IMatchImportWriter writer)
    {
        _matches = matches ?? throw new ArgumentNullException(nameof(matches));
        _performances = performances ?? throw new ArgumentNullException(nameof(performances));
        _events = events ?? throw new ArgumentNullException(nameof(events));
        _players = players ?? throw new ArgumentNullException(nameof(players));
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    public int MaxContentLength => 5_000_000;

    public MatchImportReport Validate(string content, MatchImportFormat format)
    {
        var report = new MatchImportReport();
        if (string.IsNullOrWhiteSpace(content))
        {
            report.Errors.Add(new(string.Empty, "Le fichier est vide."));
            return report;
        }
        if (content.Length > MaxContentLength)
        {
            report.Errors.Add(new(string.Empty, $"Le fichier dépasse la taille maximale ({MaxContentLength / 1_000_000} Mo)."));
            return report;
        }

        var items = format == MatchImportFormat.Json ? ParseJson(content, report) : ParseCsv(content, report);
        if (report.IsValid && items.Count == 0)
            report.Errors.Add(new(string.Empty, "Aucune donnée à importer."));
        if (!report.IsValid) return report;

        new Validator(this, report).Run(items);
        if (!report.IsValid) report.Batches.Clear();
        return report;
    }

    public MatchImportReport Import(string content, MatchImportFormat format)
    {
        var report = Validate(content, format);
        if (!report.IsValid) return report;

        try
        {
            _writer.Write(report.Batches);
            report.Imported = true;
        }
        catch (SqliteException ex)
        {
            report.Errors.Add(new(string.Empty,
                $"L'écriture a été refusée par la base de données ; aucune donnée n'a été importée ({ex.Message})."));
        }
        return report;
    }

    // ------------------------------------------------------------------ Lecture

    private static List<MatchImportItem> ParseJson(string content, MatchImportReport report)
    {
        MatchImportDocument? document;
        try
        {
            var trimmed = content.TrimStart('﻿').TrimStart();
            // Accepte un document { "matches": [...] } ou directement un tableau de matchs.
            document = trimmed.StartsWith('[')
                ? new MatchImportDocument { Matches = JsonSerializer.Deserialize<List<MatchImportItem>>(trimmed, JsonOptions) ?? new() }
                : JsonSerializer.Deserialize<MatchImportDocument>(trimmed, JsonOptions);
        }
        catch (JsonException ex)
        {
            string where = ex.LineNumber is long line ? $"Ligne {line + 1}" : string.Empty;
            report.Errors.Add(new(where, "JSON invalide : vérifiez la syntaxe et le type des valeurs (nombres, true/false)."));
            return new();
        }

        var items = document?.Matches ?? new();
        for (int i = 0; i < items.Count; i++)
        {
            var m = items[i] ?? new MatchImportItem();
            items[i] = m;
            m.Location = $"Match {i + 1}";
            m.TeamStats ??= new();
            m.Performances ??= new();
            m.Events ??= new();
            for (int j = 0; j < m.TeamStats.Count; j++) (m.TeamStats[j] ??= new()).Location = $"{m.Location} · stats équipe {j + 1}";
            for (int j = 0; j < m.Performances.Count; j++) (m.Performances[j] ??= new()).Location = $"{m.Location} · performance {j + 1}";
            for (int j = 0; j < m.Events.Count; j++) (m.Events[j] ??= new()).Location = $"{m.Location} · événement {j + 1}";
        }
        return items;
    }

    private static List<MatchImportItem> ParseCsv(string content, MatchImportReport report)
    {
        CsvTable table;
        try
        {
            table = CsvTable.Parse(content);
        }
        catch (FormatException ex)
        {
            report.Errors.Add(new(string.Empty, ex.Message));
            return new();
        }

        CsvImportKind? kind =
            table.HasColumn("player") && table.HasColumn("minutes") ? CsvImportKind.Performances :
            table.HasColumn("type") && table.HasColumn("minute") ? CsvImportKind.Events :
            table.HasColumn("homeClub") && table.HasColumn("awayClub") ? CsvImportKind.Matches : null;
        if (kind is null)
        {
            report.Errors.Add(new("Ligne 1", "En-tête non reconnu : utilisez l'un des modèles CSV fournis."));
            return new();
        }
        if (kind != CsvImportKind.Matches && !table.HasColumn("matchId"))
        {
            report.Errors.Add(new("Ligne 1", "La colonne « matchId » est obligatoire pour importer des performances ou des événements."));
            return new();
        }

        var items = new List<MatchImportItem>();
        var byMatch = new Dictionary<string, MatchImportItem>(StringComparer.OrdinalIgnoreCase);

        foreach (var row in table.Rows)
        {
            var cells = new CsvCells(table, row, report);
            if (kind == CsvImportKind.Matches)
            {
                items.Add(new MatchImportItem
                {
                    Location = cells.Location,
                    Competition = cells.Text("competition"),
                    Season = cells.Text("season"),
                    Round = cells.Text("round"),
                    HomeClub = cells.Text("homeClub"),
                    AwayClub = cells.Text("awayClub"),
                    HomeTeam = cells.Text("homeTeam"),
                    AwayTeam = cells.Text("awayTeam"),
                    Kickoff = cells.Text("kickoff"),
                    Stadium = cells.Text("stadium"),
                    Status = cells.Text("status"),
                    HomeScore = cells.NullableInt("homeScore"),
                    AwayScore = cells.NullableInt("awayScore"),
                    HomeFormation = cells.Text("homeFormation"),
                    AwayFormation = cells.Text("awayFormation"),
                    Notes = cells.Text("notes")
                });
                continue;
            }

            string matchKey = cells.Text("matchId") ?? string.Empty;
            if (!byMatch.TryGetValue(matchKey, out var item))
            {
                item = new MatchImportItem { MatchId = matchKey, Location = $"Match « {matchKey} »" };
                byMatch[matchKey] = item;
                items.Add(item);
            }

            if (kind == CsvImportKind.Performances)
            {
                item.Performances.Add(new PerformanceImportItem
                {
                    Location = cells.Location,
                    Player = cells.Text("player"),
                    Side = cells.Text("side"),
                    Starter = cells.Bool("starter"),
                    Position = cells.Text("position"),
                    ShirtNumber = cells.NullableInt("shirtNumber"),
                    Minutes = cells.Int("minutes"),
                    Goals = cells.Int("goals"),
                    Assists = cells.Int("assists"),
                    Shots = cells.Int("shots"),
                    ShotsOnTarget = cells.Int("shotsOnTarget"),
                    PassesCompleted = cells.Int("passesCompleted"),
                    PassesAttempted = cells.Int("passesAttempted"),
                    ProgressivePasses = cells.Int("progressivePasses"),
                    Interceptions = cells.Int("interceptions"),
                    Tackles = cells.Int("tackles"),
                    DuelsWon = cells.Int("duelsWon"),
                    DuelsTotal = cells.Int("duelsTotal"),
                    ExpectedGoals = cells.NullableDouble("expectedGoals"),
                    DistanceKm = cells.NullableDouble("distanceKm")
                });
            }
            else
            {
                item.Events.Add(new EventImportItem
                {
                    Location = cells.Location,
                    Minute = cells.Int("minute"),
                    AddedTime = cells.Int("addedTime"),
                    Type = cells.Text("type"),
                    Side = cells.Text("side"),
                    Player = cells.Text("player"),
                    RelatedPlayer = cells.Text("relatedPlayer"),
                    PitchX = cells.NullableDouble("pitchX"),
                    PitchY = cells.NullableDouble("pitchY"),
                    Description = cells.Text("description")
                });
            }
        }
        return items;
    }

    /// <summary>Lecture typée des cellules d'une ligne CSV ; une valeur illisible devient une erreur.</summary>
    private sealed class CsvCells(CsvTable table, CsvRow row, MatchImportReport report)
    {
        public string Location { get; } = $"Ligne {row.LineNumber}";

        public string? Text(string column) => table.Get(row, column);

        public int Int(string column) => NullableInt(column) ?? 0;

        public int? NullableInt(string column)
        {
            var raw = Text(column);
            if (raw is null) return null;
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)) return v;
            report.Errors.Add(new(Location, $"Colonne « {column} » : « {raw} » n'est pas un nombre entier."));
            return null;
        }

        public double? NullableDouble(string column)
        {
            var raw = Text(column);
            if (raw is null) return null;
            if (double.TryParse(raw.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return v;
            report.Errors.Add(new(Location, $"Colonne « {column} » : « {raw} » n'est pas un nombre."));
            return null;
        }

        public bool Bool(string column)
        {
            var raw = Text(column)?.ToLowerInvariant();
            switch (raw)
            {
                case null or "0" or "false" or "non" or "no": return false;
                case "1" or "true" or "oui" or "yes" or "x": return true;
                default:
                    report.Errors.Add(new(Location, $"Colonne « {column} » : « {raw} » n'est pas une valeur oui/non."));
                    return false;
            }
        }
    }

    // ------------------------------------------------------------------ Validation

    /// <summary>Valide les éléments lus et prépare les données à écrire.</summary>
    private sealed class Validator
    {
        private readonly MatchImportService _s;
        private readonly MatchImportReport _report;
        private readonly IReadOnlyList<CompetitionReference> _competitions;
        private readonly IReadOnlyList<ClubReference> _clubs;
        private readonly Dictionary<string, Player?> _playerCache = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<(Guid, Guid, DateTimeOffset)> _newMatchKeys = new();
        private readonly HashSet<Guid> _completedMatches = new();

        public Validator(MatchImportService service, MatchImportReport report)
        {
            _s = service;
            _report = report;
            _competitions = service._matches.GetCompetitions();
            _clubs = service._matches.GetClubs();
        }

        public void Run(IReadOnlyList<MatchImportItem> items)
        {
            foreach (var item in items)
                ValidateMatch(item);
        }

        private void Error(string location, string message) => _report.Errors.Add(new(location, message));

        private void Warn(string location, string message) => _report.Warnings.Add(new(location, message));

        private void ValidateMatch(MatchImportItem item)
        {
            Match? match;
            bool isNew = string.IsNullOrWhiteSpace(item.MatchId);
            match = isNew ? BuildMatch(item) : FindExisting(item);
            if (match is null) return;

            bool hasChildren = item.TeamStats.Count + item.Performances.Count + item.Events.Count > 0;
            if (hasChildren && match.Status is not (MatchStatus.Live or MatchStatus.Finished))
            {
                Error(item.Location, "Statistiques, performances et événements ne peuvent concerner qu'un match en cours ou terminé.");
                return;
            }

            var batch = new MatchImportBatch { MatchId = match.Id, NewMatch = isNew ? match : null };
            int errorsBefore = _report.Errors.Count;

            ValidateTeamStats(item, match, isNew, batch);
            ValidatePerformances(item, match, isNew, batch);
            ValidateEvents(item, match, isNew, batch);
            AddScoreWarnings(item, match, isNew, batch);

            if (_report.Errors.Count > errorsBefore) return;
            _report.Batches.Add(batch);
            if (isNew) _report.NewMatches++; else _report.UpdatedMatches++;
            _report.TeamStats += batch.TeamStats.Count;
            _report.Performances += batch.Performances.Count;
            _report.Events += batch.Events.Count;
        }

        private Match? FindExisting(MatchImportItem item)
        {
            if (!Guid.TryParse(item.MatchId, out var id))
            {
                Error(item.Location, $"Identifiant de match invalide : « {item.MatchId} ».");
                return null;
            }
            var match = _s._matches.GetById(id);
            if (match is null)
            {
                Error(item.Location, "Ce match n'existe pas dans la base.");
                return null;
            }
            if (!_completedMatches.Add(id))
            {
                Error(item.Location, "Ce match apparaît plusieurs fois dans le fichier : regroupez ses données.");
                return null;
            }
            if (item.Competition is not null || item.HomeClub is not null || item.AwayClub is not null || item.Kickoff is not null || item.Status is not null)
                Warn(item.Location, "Match existant : les informations générales du fichier sont ignorées (modifiez-les depuis la fiche match).");
            return match;
        }

        private Match? BuildMatch(MatchImportItem item)
        {
            var errors = new List<string>();
            // Plusieurs compétitions portent le même nom (une par saison) : on cherche d'abord
            // parmi celles de la saison indiquée dans le fichier.
            string? rowSeason = string.IsNullOrWhiteSpace(item.Season) ? null : item.Season.Trim();
            var seasonCompetitions = rowSeason is null
                ? _competitions
                : _competitions.Where(c => string.IsNullOrEmpty(c.Season) || string.Equals(c.Season, rowSeason, StringComparison.Ordinal)).ToList();
            var competition = Resolve(seasonCompetitions, item.Competition, c => c.Id, c => c.Name, "Compétition", errors);
            if (competition is null && rowSeason is not null && errors.Count > 0 && errors[^1].StartsWith("Compétition introuvable", StringComparison.Ordinal))
                errors[^1] = errors[^1].TrimEnd('.') + $" pour la saison {rowSeason}.";
            var home = Resolve(_clubs, item.HomeClub, c => c.Id, c => c.Name, "Club domicile", errors);
            var away = Resolve(_clubs, item.AwayClub, c => c.Id, c => c.Name, "Club extérieur", errors);

            DateTimeOffset kickoff = default;
            if (string.IsNullOrWhiteSpace(item.Kickoff)) errors.Add("La date du coup d'envoi est obligatoire (kickoff).");
            else if (!TryParseDate(item.Kickoff, out kickoff)) errors.Add($"Date de coup d'envoi illisible : « {item.Kickoff} » (format attendu 2025-09-14T15:00:00+02:00).");

            var status = MatchStatus.Scheduled;
            if (item.Status is not null && !TryParseEnum(item.Status, MatchLabels.Status, out status))
                errors.Add($"État inconnu : « {item.Status} » (Scheduled, Live, Finished, Postponed, Cancelled).");

            var match = new Match
            {
                CompetitionId = competition?.Id ?? Guid.Empty,
                Season = string.IsNullOrWhiteSpace(item.Season) ? competition?.Season ?? string.Empty : item.Season.Trim(),
                Round = item.Round?.Trim() ?? string.Empty,
                HomeClubId = home?.Id ?? Guid.Empty,
                AwayClubId = away?.Id ?? Guid.Empty,
                HomeTeamName = item.HomeTeam?.Trim() ?? string.Empty,
                AwayTeamName = item.AwayTeam?.Trim() ?? string.Empty,
                KickoffAt = kickoff,
                Stadium = item.Stadium?.Trim() ?? string.Empty,
                Status = status,
                HomeScore = item.HomeScore,
                AwayScore = item.AwayScore,
                HomeFormation = item.HomeFormation?.Trim() ?? string.Empty,
                AwayFormation = item.AwayFormation?.Trim() ?? string.Empty,
                Notes = item.Notes?.Trim() ?? string.Empty,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow
            };

            if (errors.Count == 0)
            {
                errors.AddRange(MatchRules.Validate(match));
                if (errors.Count == 0 && IsDuplicate(match))
                    errors.Add("Un match entre ces deux clubs existe déjà à cette date (base ou fichier).");
            }

            foreach (var e in errors) Error(item.Location, e);
            return errors.Count == 0 ? match : null;
        }

        private bool IsDuplicate(Match match)
        {
            if (!_newMatchKeys.Add((match.HomeClubId, match.AwayClubId, match.KickoffAt.ToUniversalTime())))
                return true;
            var sameDay = _s._matches.Search(new MatchSearchCriteria
            {
                ClubId = match.HomeClubId,
                From = match.KickoffAt.AddHours(-12),
                To = match.KickoffAt.AddHours(12)
            });
            return sameDay.Any(o => o.Match.HomeClubId == match.HomeClubId && o.Match.AwayClubId == match.AwayClubId);
        }

        private void ValidateTeamStats(MatchImportItem item, Match match, bool isNew, MatchImportBatch batch)
        {
            var bySide = new Dictionary<TeamSide, (MatchTeamStats Stats, string Location)>();
            foreach (var s in item.TeamStats)
            {
                if (!TryParseEnum(s.Side, MatchLabels.Side, out TeamSide side))
                {
                    Error(s.Location, $"Équipe inconnue : « {s.Side} » (Home ou Away).");
                    continue;
                }
                if (bySide.ContainsKey(side))
                {
                    Error(s.Location, $"Statistiques {MatchLabels.Side(side).ToLowerInvariant()} déjà fournies pour ce match.");
                    continue;
                }
                bySide[side] = (new MatchTeamStats
                {
                    MatchId = match.Id,
                    Side = side,
                    PossessionPct = s.Possession,
                    Shots = s.Shots,
                    ShotsOnTarget = s.ShotsOnTarget,
                    Corners = s.Corners,
                    Fouls = s.Fouls,
                    PassesCompleted = s.PassesCompleted,
                    PassesAttempted = s.PassesAttempted,
                    DuelsWon = s.DuelsWon,
                    UpdatedAt = DateTimeOffset.UtcNow
                }, s.Location);
            }

            foreach (var (side, (stats, location)) in bySide)
            {
                var other = side == TeamSide.Home ? TeamSide.Away : TeamSide.Home;
                MatchTeamStats? opponent = bySide.TryGetValue(other, out var o) ? o.Stats : null;
                foreach (var e in PerformanceRules.Validate(stats, opponent)) Error(location, e);
                batch.TeamStats.Add(stats);
            }

            if (!isNew && bySide.Count > 0)
                Warn(item.Location, "Les statistiques collectives fournies remplacent celles déjà enregistrées pour ce match.");
        }

        private void ValidatePerformances(MatchImportItem item, Match match, bool isNew, MatchImportBatch batch)
        {
            var seen = new HashSet<Guid>();
            foreach (var p in item.Performances)
            {
                var errors = new List<string>();
                var player = ResolvePlayer(p.Player, "joueur", errors);
                TeamSide? side = null;
                if (TryParseEnum(p.Side, MatchLabels.Side, out TeamSide parsed)) side = parsed;
                else errors.Add($"Équipe inconnue : « {p.Side} » (Home ou Away).");

                if (player is not null)
                {
                    if (!seen.Add(player.Id)) errors.Add($"{player.FullName} figure plusieurs fois dans ce match.");
                    else if (!isNew && _s._performances.GetByMatchAndPlayer(match.Id, player.Id) is not null)
                        errors.Add($"Une performance existe déjà pour {player.FullName} dans ce match (modifiez-la depuis la fiche match).");
                }

                var performance = new MatchPerformance
                {
                    PlayerId = player?.Id ?? Guid.Empty,
                    MatchId = match.Id,
                    TeamSide = side,
                    IsStarter = p.Starter,
                    Position = p.Position?.Trim().ToUpperInvariant() ?? string.Empty,
                    ShirtNumber = p.ShirtNumber,
                    MinutesPlayed = p.Minutes,
                    Goals = p.Goals,
                    Assists = p.Assists,
                    Shots = p.Shots,
                    ShotsOnTarget = p.ShotsOnTarget,
                    PassesCompleted = p.PassesCompleted,
                    PassesAttempted = p.PassesAttempted,
                    ProgressivePasses = p.ProgressivePasses,
                    Interceptions = p.Interceptions,
                    Tackles = p.Tackles,
                    DuelsWon = p.DuelsWon,
                    DuelsTotal = p.DuelsTotal,
                    ExpectedGoals = p.ExpectedGoals,
                    DistanceKm = p.DistanceKm
                };
                if (player is not null && side is not null)
                    errors.AddRange(PerformanceRules.Validate(performance));

                foreach (var e in errors.Distinct()) Error(p.Location, e);
                if (errors.Count > 0) continue;

                // Date et adversaire dérivés du match, comme lors de la saisie manuelle.
                var opponentId = match.GetClubId(side == TeamSide.Home ? TeamSide.Away : TeamSide.Home);
                performance.MatchDate = DateOnly.FromDateTime(match.KickoffAt.ToLocalTime().DateTime);
                performance.Opponent = _clubs.FirstOrDefault(c => c.Id == opponentId)?.Name ?? string.Empty;
                batch.Performances.Add(performance);
            }
        }

        private void ValidateEvents(MatchImportItem item, Match match, bool isNew, MatchImportBatch batch)
        {
            var existing = isNew ? new List<MatchEvent>() : _s._events.GetByMatchId(match.Id).ToList();
            int nextSequence = existing.Count == 0 ? 1 : existing.Max(e => e.Sequence) + 1;
            var candidates = new List<(MatchEvent Event, string Location)>();

            foreach (var ev in item.Events)
            {
                var errors = new List<string>();
                if (!TryParseEnum(ev.Type, MatchLabels.EventType, out MatchEventType type))
                {
                    Error(ev.Location, $"Type d'événement inconnu : « {ev.Type} ».");
                    continue;
                }
                TeamSide? side = null;
                if (!string.IsNullOrWhiteSpace(ev.Side))
                {
                    if (TryParseEnum(ev.Side, MatchLabels.Side, out TeamSide parsed)) side = parsed;
                    else errors.Add($"Équipe inconnue : « {ev.Side} » (Home ou Away).");
                }
                var player = string.IsNullOrWhiteSpace(ev.Player) ? null : ResolvePlayer(ev.Player, "joueur", errors);
                var related = string.IsNullOrWhiteSpace(ev.RelatedPlayer) ? null : ResolvePlayer(ev.RelatedPlayer, "joueur associé", errors);

                var matchEvent = new MatchEvent
                {
                    MatchId = match.Id,
                    Type = type,
                    Side = side,
                    PlayerId = player?.Id,
                    RelatedPlayerId = related?.Id,
                    Minute = ev.Minute,
                    AddedTime = ev.AddedTime,
                    PitchX = ev.PitchX,
                    PitchY = ev.PitchY,
                    Description = ev.Description?.Trim() ?? string.Empty,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                if (errors.Count == 0) errors.AddRange(MatchEventRules.Validate(matchEvent));

                // Un joueur ne peut pas agir pour l'équipe adverse de celle pour laquelle il a joué.
                foreach (var p in new[] { player, related }.Where(p => p is not null))
                {
                    var playedFor = batch.Performances.FirstOrDefault(x => x.PlayerId == p!.Id)?.TeamSide
                        ?? (isNew ? null : _s._performances.GetByMatchAndPlayer(match.Id, p!.Id)?.TeamSide);
                    if (side.HasValue && playedFor.HasValue && playedFor != side)
                        errors.Add($"{p!.FullName} a joué pour l'autre équipe dans ce match.");
                }

                foreach (var e in errors.Distinct()) Error(ev.Location, e);
                if (errors.Count == 0) candidates.Add((matchEvent, ev.Location));
            }

            // Contrôles chronologiques sur l'ensemble (existant + fichier), dans l'ordre du match.
            var ordered = candidates
                .OrderBy(c => c.Event.Minute).ThenBy(c => c.Event.AddedTime)
                .ToList();
            foreach (var (e, _) in ordered) e.Sequence = nextSequence++;

            var all = existing.Concat(ordered.Select(c => c.Event)).ToList();
            foreach (var (e, location) in ordered)
            {
                var timelineErrors = MatchEventRules.ValidateAgainstTimeline(e, all);
                foreach (var message in timelineErrors) Error(location, message);
            }

            foreach (var (e, _) in ordered)
            {
                e.Sequence = 0; // séquence définitive attribuée par la base, dans cet ordre
                batch.Events.Add(e);
            }
        }

        private void AddScoreWarnings(MatchImportItem item, Match match, bool isNew, MatchImportBatch batch)
        {
            if (match.HomeScore is not int homeScore || match.AwayScore is not int awayScore) return;

            var events = (isNew ? Enumerable.Empty<MatchEvent>() : _s._events.GetByMatchId(match.Id)).Concat(batch.Events).ToList();
            var sides = events.Select(MatchEventRules.ScoringSide).ToList();
            int home = sides.Count(s => s == TeamSide.Home), away = sides.Count(s => s == TeamSide.Away);
            if (home + away > 0 && (home != homeScore || away != awayScore))
                Warn(item.Location, $"Les buts des événements ({home} - {away}) ne correspondent pas au score ({homeScore} - {awayScore}).");

            foreach (var side in new[] { TeamSide.Home, TeamSide.Away })
            {
                int goals = batch.Performances.Where(p => p.TeamSide == side).Sum(p => p.Goals);
                int score = side == TeamSide.Home ? homeScore : awayScore;
                if (goals > score)
                    Warn(item.Location, $"Les buts des joueurs ({MatchLabels.Side(side).ToLowerInvariant()} : {goals}) dépassent le score ({score}).");
            }
        }

        private Player? ResolvePlayer(string? reference, string label, List<string> errors)
        {
            if (string.IsNullOrWhiteSpace(reference))
            {
                errors.Add($"Le {label} est obligatoire.");
                return null;
            }
            reference = reference.Trim();
            if (_playerCache.TryGetValue(reference, out var cached))
            {
                if (cached is null) errors.Add($"{Capitalize(label)} introuvable ou ambigu : « {reference} ».");
                return cached;
            }

            Player? player = null;
            string? problem = null;
            if (Guid.TryParse(reference, out var id))
            {
                player = _s._players.GetById(id);
                if (player is null) problem = $"{Capitalize(label)} introuvable : « {reference} ».";
            }
            else
            {
                var matches = _s._players.Search(name: reference)
                    .Where(p => string.Equals(p.FullName.Trim(), reference, StringComparison.CurrentCultureIgnoreCase))
                    .ToList();
                if (matches.Count == 1) player = matches[0];
                else problem = matches.Count == 0
                    ? $"{Capitalize(label)} introuvable : « {reference} »."
                    : $"Plusieurs joueurs s'appellent « {reference} » : utilisez leur identifiant.";
            }

            _playerCache[reference] = player;
            if (problem is not null) errors.Add(problem);
            return player;
        }

        private static T? Resolve<T>(IReadOnlyList<T> items, string? reference, Func<T, Guid> id, Func<T, string> name, string label, List<string> errors)
            where T : class
        {
            if (string.IsNullOrWhiteSpace(reference))
            {
                errors.Add($"{label} : valeur obligatoire.");
                return null;
            }
            reference = reference.Trim();
            var found = Guid.TryParse(reference, out var guid)
                ? items.Where(i => id(i) == guid).ToList()
                : items.Where(i => string.Equals(name(i).Trim(), reference, StringComparison.CurrentCultureIgnoreCase)).ToList();
            if (found.Count == 1) return found[0];
            errors.Add(found.Count == 0
                ? $"{label} introuvable : « {reference} »."
                : $"{label} ambigu : plusieurs éléments s'appellent « {reference} », utilisez l'identifiant.");
            return null;
        }

        private static string Capitalize(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
    }

    /// <summary>Accepte le nom technique (Finished), le libellé français (Terminé) ou la valeur numérique.</summary>
    internal static bool TryParseEnum<T>(string? raw, Func<T, string> label, out T value) where T : struct, Enum
    {
        value = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        raw = raw.Trim();
        foreach (var candidate in Enum.GetValues<T>())
        {
            if (string.Equals(candidate.ToString(), raw, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(label(candidate), raw, StringComparison.CurrentCultureIgnoreCase))
            {
                value = candidate;
                return true;
            }
        }
        if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) && Enum.IsDefined(typeof(T), number))
        {
            value = (T)Enum.ToObject(typeof(T), number);
            return true;
        }
        return false;
    }

    /// <summary>Date ISO 8601 (avec ou sans fuseau ; sans fuseau = heure locale) ou format français jj/mm/aaaa hh:mm.</summary>
    internal static bool TryParseDate(string raw, out DateTimeOffset value)
    {
        raw = raw.Trim();
        // Les dates avec « / » sont toujours lues au format français (jamais mois/jour).
        return raw.Contains('/')
            ? DateTimeOffset.TryParseExact(raw, new[] { "dd/MM/yyyy HH:mm", "dd/MM/yyyy H:mm", "dd/MM/yyyy" }, French, DateTimeStyles.AssumeLocal, out value)
            : DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out value);
    }

    // ------------------------------------------------------------------ Modèles

    public string JsonTemplate => """
        {
          "matches": [
            {
              "competition": "Nom ou identifiant de la compétition",
              "season": "2025/2026",
              "round": "J5",
              "homeClub": "Nom ou identifiant du club domicile",
              "awayClub": "Nom ou identifiant du club extérieur",
              "homeTeam": "Équipe première",
              "awayTeam": "Équipe première",
              "kickoff": "2025-09-14T15:00:00+02:00",
              "stadium": "Stade",
              "status": "Finished",
              "homeScore": 2,
              "awayScore": 1,
              "homeFormation": "4-3-3",
              "awayFormation": "4-4-2",
              "teamStats": [
                { "side": "Home", "possession": 55, "shots": 12, "shotsOnTarget": 5, "corners": 6, "fouls": 10, "passesCompleted": 420, "passesAttempted": 500, "duelsWon": 48 },
                { "side": "Away", "possession": 45, "shots": 8, "shotsOnTarget": 3 }
              ],
              "performances": [
                { "player": "Nom exact ou identifiant", "side": "Home", "starter": true, "position": "ST", "shirtNumber": 9,
                  "minutes": 90, "goals": 1, "assists": 0, "shots": 4, "shotsOnTarget": 2, "passesCompleted": 18, "passesAttempted": 25,
                  "progressivePasses": 3, "interceptions": 0, "tackles": 1, "duelsWon": 6, "duelsTotal": 11, "expectedGoals": 0.65, "distanceKm": 10.4 }
              ],
              "events": [
                { "minute": 0, "type": "KickOff" },
                { "minute": 23, "type": "Goal", "side": "Home", "player": "Nom exact ou identifiant", "relatedPlayer": "Passeur (facultatif)", "pitchX": 90, "pitchY": 48 },
                { "minute": 90, "addedTime": 3, "type": "FullTime" }
              ]
            }
          ]
        }
        """;

    public string GetCsvTemplate(CsvImportKind kind) => kind switch
    {
        CsvImportKind.Matches =>
            "competition;season;round;homeClub;awayClub;homeTeam;awayTeam;kickoff;stadium;status;homeScore;awayScore;homeFormation;awayFormation;notes\n" +
            "Ligue 1;2025/2026;J5;Club A;Club B;;;2025-09-14T15:00:00+02:00;Stade A;Finished;2;1;4-3-3;4-4-2;\n",
        CsvImportKind.Performances =>
            "matchId;player;side;starter;position;shirtNumber;minutes;goals;assists;shots;shotsOnTarget;passesCompleted;passesAttempted;progressivePasses;interceptions;tackles;duelsWon;duelsTotal;expectedGoals;distanceKm\n" +
            "00000000-0000-0000-0000-000000000000;Nom du joueur;Home;oui;ST;9;90;1;0;4;2;18;25;3;0;1;6;11;0,65;10,4\n",
        CsvImportKind.Events =>
            "matchId;minute;addedTime;type;side;player;relatedPlayer;pitchX;pitchY;description\n" +
            "00000000-0000-0000-0000-000000000000;23;0;Goal;Home;Nom du buteur;Nom du passeur;90;48;\n",
        _ => string.Empty
    };
}
