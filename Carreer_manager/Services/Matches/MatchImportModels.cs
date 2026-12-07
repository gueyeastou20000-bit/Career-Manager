using System.Text.Json.Serialization;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

public enum MatchImportFormat
{
    Json = 0,
    Csv = 1
}

/// <summary>Anomalie détectée lors de la validation d'un import.</summary>
public sealed record MatchImportIssue(string Location, string Message)
{
    public override string ToString() => string.IsNullOrEmpty(Location) ? Message : $"{Location} : {Message}";
}

/// <summary>
/// Résultat de l'analyse d'un fichier : erreurs bloquantes, avertissements et volumes.
/// Rien n'est écrit tant qu'il reste une erreur.
/// </summary>
public sealed class MatchImportReport
{
    public List<MatchImportIssue> Errors { get; } = new();

    public List<MatchImportIssue> Warnings { get; } = new();

    public int NewMatches { get; set; }

    public int UpdatedMatches { get; set; }

    public int TeamStats { get; set; }

    public int Performances { get; set; }

    public int Events { get; set; }

    /// <summary>Vrai si l'import a été écrit en base.</summary>
    public bool Imported { get; set; }

    public bool IsValid => Errors.Count == 0;

    internal List<MatchImportBatch> Batches { get; } = new();

    public string Summary =>
        $"{NewMatches} match(s) créé(s), {UpdatedMatches} match(s) complété(s), " +
        $"{TeamStats} fiche(s) de stats collectives, {Performances} performance(s), {Events} événement(s).";
}

/// <summary>Document JSON d'import (voir <see cref="MatchImportService.JsonExample"/>).</summary>
public sealed class MatchImportDocument
{
    [JsonPropertyName("matches")]
    public List<MatchImportItem> Matches { get; set; } = new();
}

/// <summary>
/// Un match à créer, ou un match existant à compléter si <see cref="MatchId"/> est renseigné.
/// Compétition, clubs et joueurs sont désignés par identifiant ou par nom exact.
/// </summary>
public sealed class MatchImportItem
{
    [JsonPropertyName("matchId")] public string? MatchId { get; set; }
    [JsonPropertyName("competition")] public string? Competition { get; set; }
    [JsonPropertyName("season")] public string? Season { get; set; }
    [JsonPropertyName("round")] public string? Round { get; set; }
    [JsonPropertyName("homeClub")] public string? HomeClub { get; set; }
    [JsonPropertyName("awayClub")] public string? AwayClub { get; set; }
    [JsonPropertyName("homeTeam")] public string? HomeTeam { get; set; }
    [JsonPropertyName("awayTeam")] public string? AwayTeam { get; set; }
    [JsonPropertyName("kickoff")] public string? Kickoff { get; set; }
    [JsonPropertyName("stadium")] public string? Stadium { get; set; }
    [JsonPropertyName("status")] public string? Status { get; set; }
    [JsonPropertyName("homeScore")] public int? HomeScore { get; set; }
    [JsonPropertyName("awayScore")] public int? AwayScore { get; set; }
    [JsonPropertyName("homeFormation")] public string? HomeFormation { get; set; }
    [JsonPropertyName("awayFormation")] public string? AwayFormation { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
    [JsonPropertyName("teamStats")] public List<TeamStatsImportItem> TeamStats { get; set; } = new();
    [JsonPropertyName("performances")] public List<PerformanceImportItem> Performances { get; set; } = new();
    [JsonPropertyName("events")] public List<EventImportItem> Events { get; set; } = new();

    /// <summary>Emplacement dans le fichier source (pour les messages d'erreur).</summary>
    [JsonIgnore] public string Location { get; set; } = string.Empty;
}

public sealed class TeamStatsImportItem
{
    [JsonPropertyName("side")] public string? Side { get; set; }
    [JsonPropertyName("possession")] public double? Possession { get; set; }
    [JsonPropertyName("shots")] public int? Shots { get; set; }
    [JsonPropertyName("shotsOnTarget")] public int? ShotsOnTarget { get; set; }
    [JsonPropertyName("corners")] public int? Corners { get; set; }
    [JsonPropertyName("fouls")] public int? Fouls { get; set; }
    [JsonPropertyName("passesCompleted")] public int? PassesCompleted { get; set; }
    [JsonPropertyName("passesAttempted")] public int? PassesAttempted { get; set; }
    [JsonPropertyName("duelsWon")] public int? DuelsWon { get; set; }
    [JsonIgnore] public string Location { get; set; } = string.Empty;
}

public sealed class PerformanceImportItem
{
    [JsonPropertyName("player")] public string? Player { get; set; }
    [JsonPropertyName("side")] public string? Side { get; set; }
    [JsonPropertyName("starter")] public bool Starter { get; set; }
    [JsonPropertyName("position")] public string? Position { get; set; }
    [JsonPropertyName("shirtNumber")] public int? ShirtNumber { get; set; }
    [JsonPropertyName("minutes")] public int Minutes { get; set; }
    [JsonPropertyName("goals")] public int Goals { get; set; }
    [JsonPropertyName("assists")] public int Assists { get; set; }
    [JsonPropertyName("shots")] public int Shots { get; set; }
    [JsonPropertyName("shotsOnTarget")] public int ShotsOnTarget { get; set; }
    [JsonPropertyName("passesCompleted")] public int PassesCompleted { get; set; }
    [JsonPropertyName("passesAttempted")] public int PassesAttempted { get; set; }
    [JsonPropertyName("progressivePasses")] public int ProgressivePasses { get; set; }
    [JsonPropertyName("interceptions")] public int Interceptions { get; set; }
    [JsonPropertyName("tackles")] public int Tackles { get; set; }
    [JsonPropertyName("duelsWon")] public int DuelsWon { get; set; }
    [JsonPropertyName("duelsTotal")] public int DuelsTotal { get; set; }
    [JsonPropertyName("expectedGoals")] public double? ExpectedGoals { get; set; }
    [JsonPropertyName("distanceKm")] public double? DistanceKm { get; set; }
    [JsonIgnore] public string Location { get; set; } = string.Empty;
}

public sealed class EventImportItem
{
    [JsonPropertyName("minute")] public int Minute { get; set; }
    [JsonPropertyName("addedTime")] public int AddedTime { get; set; }
    [JsonPropertyName("type")] public string? Type { get; set; }
    [JsonPropertyName("side")] public string? Side { get; set; }
    [JsonPropertyName("player")] public string? Player { get; set; }
    [JsonPropertyName("relatedPlayer")] public string? RelatedPlayer { get; set; }
    [JsonPropertyName("pitchX")] public double? PitchX { get; set; }
    [JsonPropertyName("pitchY")] public double? PitchY { get; set; }
    [JsonPropertyName("description")] public string? Description { get; set; }
    [JsonIgnore] public string Location { get; set; } = string.Empty;
}
