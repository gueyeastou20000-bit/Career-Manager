using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Données nécessaires à la visualisation du terrain. Toutes les coordonnées sont
/// exprimées dans le repère « terrain affiché » (0 à 100) : l'équipe à domicile attaque
/// vers la droite, l'équipe extérieure vers la gauche (coordonnées miroir).
/// </summary>
public sealed record MatchPitchData(
    MatchOverview Overview,
    IReadOnlyList<PitchPlayer> Players,
    IReadOnlyList<PitchAction> Actions,
    IReadOnlyList<PitchEventMarker> Events,
    MatchTeamStatistics TeamStatistics);

/// <summary>Joueur titulaire positionné selon la formation (dans sa moitié de terrain).</summary>
public sealed record PitchPlayer(
    Guid PerformanceId,
    Guid PlayerId,
    string Name,
    TeamSide Side,
    int? ShirtNumber,
    string Position,
    double X,
    double Y)
{
    public string Label => ShirtNumber?.ToString() ?? (Position.Length > 0 ? Position : Name[..1]);
}

/// <summary>Action spatiale (tir, passe clé…) d'un joueur.</summary>
public sealed record PitchAction(
    PitchEvent Source,
    TeamSide Side,
    string PlayerName,
    double StartX,
    double StartY,
    double EndX,
    double EndY)
{
    public string Description =>
        $"{(Source.Minute.HasValue ? Source.Minute + "' · " : string.Empty)}{MatchPitchLabels.Action(Source.Type)} · {PlayerName}" +
        (Source.IsSuccessful switch { true => " · réussi", false => " · manqué", _ => string.Empty }) +
        (Source.ExpectedGoals.HasValue ? $" · xG {Source.ExpectedGoals:0.00}" : string.Empty);
}

/// <summary>Événement du fil du match localisé sur le terrain.</summary>
public sealed record PitchEventMarker(MatchTimelineEntry Entry, double X, double Y);

/// <summary>Couches affichables sur le terrain (combinables).</summary>
[Flags]
public enum PitchLayers
{
    None = 0,
    Formations = 1,
    Shots = 2,
    KeyPasses = 4,
    OtherActions = 8,
    MatchEvents = 16,
    All = Formations | Shots | KeyPasses | OtherActions | MatchEvents
}

public static class MatchPitchLabels
{
    public static string Action(EventType type) => type switch
    {
        EventType.Shot => "Tir",
        EventType.KeyPass => "Passe clé",
        EventType.ProgressivePass => "Passe progressive",
        EventType.Dribble => "Dribble",
        EventType.BallRecovery => "Récupération",
        EventType.Tackle => "Tacle",
        EventType.Interception => "Interception",
        _ => type.ToString()
    };

    public static PitchLayers Layer(EventType type) => type switch
    {
        EventType.Shot => PitchLayers.Shots,
        EventType.KeyPass => PitchLayers.KeyPasses,
        _ => PitchLayers.OtherActions
    };
}
