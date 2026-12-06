using Carreer_manager.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Action spatiale d'un joueur (tir, passe clé, tacle...) rattachée à sa performance.
/// Coordonnées de 0 à 100 : X dans l'axe du jeu (attaque vers 100), Y dans la largeur.
/// </summary>
public sealed class PitchEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MatchPerformanceId { get; set; }
    public EventType Type { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public int VideoTimestampSec { get; set; }

    /// <summary>Minute du match, si connue.</summary>
    public int? Minute { get; set; }

    /// <summary>Action réussie (tir cadré, passe réussie...), si connue.</summary>
    public bool? IsSuccessful { get; set; }

    /// <summary>xG du tir, si disponible.</summary>
    public double? ExpectedGoals { get; set; }
}
