using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Interface publique d'enregistrement et de consultation du fil des matchs.
/// </summary>
public interface IMatchEventService
{
    /// <summary>Fil du match dans l'ordre chronologique.</summary>
    IReadOnlyList<MatchTimelineEntry> GetTimeline(Guid matchId);

    /// <summary>Joueurs sélectionnables pour une équipe : effectif du club et joueurs ayant une performance dans le match.</summary>
    IReadOnlyList<Player> GetSelectablePlayers(Guid matchId, TeamSide side);

    /// <summary>Score reconstitué à partir des buts enregistrés (domicile, extérieur).</summary>
    (int Home, int Away) GetScoreFromEvents(Guid matchId);

    /// <summary>Avertissements de cohérence entre le fil et le score officiel (liste vide si cohérent).</summary>
    IReadOnlyList<string> GetConsistencyWarnings(Guid matchId);

    MatchEvent Record(MatchEvent matchEvent);

    void Update(MatchEvent matchEvent);

    void Delete(Guid eventId);
}
