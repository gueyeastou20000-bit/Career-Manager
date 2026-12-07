using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Interface publique de l'historique des performances d'un joueur.
/// Seuls les matchs terminés (et les performances historiques sans match) sont pris en compte.
/// Statistiques objectives et évaluations subjectives sont fournies séparément.
/// </summary>
public interface IPerformanceHistoryService
{
    /// <summary>Joueurs disponibles (via le module joueurs), triés par nom.</summary>
    IReadOnlyList<Player> GetPlayers(string? search = null);

    /// <summary>Saisons dans lesquelles le joueur a une performance, de la plus récente à la plus ancienne.</summary>
    IReadOnlyList<string> GetPlayerSeasons(Guid playerId);

    /// <summary>Historique match par match (du plus ancien au plus récent), filtrable par saison.</summary>
    PlayerPerformanceHistory GetHistory(Guid playerId, string? season = null);

    /// <summary>Synthèse par saison (de la plus récente à la plus ancienne).</summary>
    IReadOnlyList<PlayerSeasonSummary> GetSeasonSummaries(Guid playerId);

    /// <summary>Courbe d'évolution d'un indicateur, avec moyenne mobile sur 3 matchs.</summary>
    PerformanceSeries GetSeries(Guid playerId, PerformanceMetric metric, string? season = null);

    /// <summary>
    /// Données de comparaison entre joueurs (totaux, valeurs /90, note moyenne),
    /// sur une saison ou sur l'ensemble des matchs enregistrés.
    /// </summary>
    IReadOnlyList<PlayerComparisonRow> Compare(IEnumerable<Guid> playerIds, string? season = null);

    /// <summary>
    /// Recalcule et enregistre les statistiques agrégées (PlayerSeasonStats) du joueur,
    /// une ligne par saison et compétition, à partir des performances des matchs terminés.
    /// </summary>
    IReadOnlyList<PlayerSeasonStat> RefreshSeasonStats(Guid playerId);
}
