using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Interface publique des statistiques objectives (collectives et individuelles).
/// Ne contient aucune évaluation subjective (gérées par le service de notation).
/// </summary>
public interface IMatchStatisticsService
{
    MatchTeamStatistics GetTeamStatistics(Guid matchId);

    void SaveTeamStatistics(Guid matchId, MatchTeamStats? home, MatchTeamStats? away);

    /// <summary>Statistiques individuelles d'un match (titulaires puis remplaçants, par équipe).</summary>
    IReadOnlyList<PlayerMatchStatLine> GetPlayerStatistics(Guid matchId);

    /// <summary>Toutes les performances d'un joueur (consultation par joueur).</summary>
    IReadOnlyList<MatchPerformance> GetPlayerPerformances(Guid playerId);

    /// <summary>Crée ou met à jour la performance (unicité joueur + match).</summary>
    MatchPerformance SavePlayerPerformance(MatchPerformance performance);

    void DeletePlayerPerformance(Guid performanceId);

    /// <summary>Avertissements de cohérence (ex. buts des joueurs supérieurs au score).</summary>
    IReadOnlyList<string> GetConsistencyWarnings(Guid matchId);
}
