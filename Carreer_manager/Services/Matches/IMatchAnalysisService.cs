using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Interface publique de l'analyse visuelle d'un match (terrain tactique).
/// Conçue pour accueillir des analyses plus avancées (heatmaps, réseaux de passes…)
/// en ajoutant des données à <see cref="MatchPitchData"/> sans changer les écrans existants.
/// </summary>
public interface IMatchAnalysisService
{
    MatchPitchData? GetPitchData(Guid matchId);

    /// <summary>Enregistre une action spatiale (coordonnées dans le repère de l'équipe : attaque vers 100).</summary>
    PitchEvent RecordAction(PitchEvent action);

    void DeleteAction(Guid actionId);

    /// <summary>Fixe la position d'un titulaire dans la formation (repère de l'équipe, 0 à 100).</summary>
    void SetFormationPosition(Guid performanceId, double x, double y);
}
