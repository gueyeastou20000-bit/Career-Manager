# F7 — Historique et évolution des performances

Prérequis : **F1 à F6 appliquées**. Archive : `F7-historique-performances.zip` (11 fichiers). Extraire à la racine du dépôt en remplaçant les fichiers existants.

## Objectif
Suivre un joueur dans le temps : notes match par match, statistiques de match, évolution graphique, vue par saison, comparaison par 90 minutes et données prêtes pour la comparaison entre joueurs.

## Fichiers

### Nouveaux
| Fichier | Rôle |
|---|---|
| `Services/Matches/IPerformanceHistoryService.cs` | **Interface publique** pour les autres modules (comparateur, rapports, profil joueur) |
| `Services/Matches/PerformanceHistoryService.cs` | Implémentation |
| `Services/Matches/PerformanceHistoryModels.cs` | `PerformanceHistoryEntry`, `PlayerPerformanceHistory`, `PlayerSeasonSummary`, `PerformanceSeries`, `PlayerComparisonRow`, `PerformanceMetric` |
| `Components/PerformanceChart.cs` | Courbe d'évolution (valeurs, moyenne mobile sur 3 matchs, moyenne de la période) |
| `Pages/PerformanceHistoryPage.xaml(.cs)` | Écran : onglets Match par match / Évolution / Par saison / Comparaison |
| `tests/.../PerformanceHistoryTestSuite.cs` | 6 tests |

### Modifiés
| Fichier | Modification |
|---|---|
| `Services/Navigation/NavigationCatalog.cs` | ⚠️ **Nouvelle route** `PerformanceHistory` « Historique & Évolution » (espace Scouting, rôles staff) |
| `Services/Navigation/NavigationService.cs` | ⚠️ `["PerformanceHistory"] = typeof(PerformanceHistoryPage)` |
| `App.xaml.cs` | Ajout de `App.PerformanceHistoryService` |
| `tests/.../Program.cs` | Appel de `PerformanceHistoryTestSuite.Run(Check)` |

> **À annoncer à l'équipe (structure)** : une entrée de menu est ajoutée. Je n'ai pas réutilisé les pages provisoires `Players` ou `MyStats`, qui appartiennent à d'autres membres. La page accepte un `Guid` de joueur en paramètre de navigation, ce qui permet de l'ouvrir depuis la fiche joueur.

## Interface publique (`IPerformanceHistoryService`)
| Méthode | Usage |
|---|---|
| `GetPlayers(search)` | Liste des joueurs (passe par `IPlayerRepository`, sans SQL direct) |
| `GetPlayerSeasons(playerId)` | Saisons jouées |
| `GetHistory(playerId, season?)` | Historique match par match, totaux et note moyenne |
| `GetSeasonSummaries(playerId)` | Synthèse par saison |
| `GetSeries(playerId, metric, season?)` | Courbe d'évolution d'un indicateur |
| `Compare(playerIds, season?)` | **Données de comparaison** : totaux, valeurs /90, note moyenne |
| `RefreshSeasonStats(playerId)` | Recalcule `PlayerSeasonStats`, une ligne par saison et par compétition |

## Règles de calcul
- **Matchs pris en compte** : uniquement les matchs **terminés**, plus les performances historiques sans match (`MatchId` nul, antérieures à F1). Ces dernières apparaissent dans l'historique mais pas dans les saisons.
- **Objectif et subjectif séparés** : chaque ligne contient la performance (statistiques) d'un côté et la note moyenne de l'autre.
- **Notes** : seules les évaluations actuelles comptent, pas les versions remplacées. La moyenne d'une période donne le même poids à chaque match évalué.
- **Valeurs par 90 minutes** : calculées avec `Per90Stats` (F4). Les xG et la distance sont rapportés aux seules minutes où la donnée existe. En dessous de 270 minutes, les valeurs sont signalées comme peu représentatives.
- **Courbe d'évolution** :
  - un match sans donnée (xG ou distance absents, match non évalué) laisse un trou dans la courbe au lieu de compter comme 0 ;
  - les matchs à 0 minute sont ignorés, sauf pour l'indicateur « minutes ».
- **`PlayerSeasonStats`** :
  - `PassCompletionRate` est enregistré en **pourcentage (0–100)** ;
  - xG et distance valent 0 quand la donnée est indisponible, car les colonnes de cette table ne sont pas nullables. Le schéma n'est pas modifié ;
  - le recalcul peut être relancé sans créer de doublons (upsert) et ne supprime aucune ligne existante.

## Vérification
- Tests : **142 réussis, 0 échec**. Ils couvrent l'ordre chronologique, l'exclusion des matchs non terminés, la révision des notes, le filtre par saison, la moyenne mobile, les trous de données, les valeurs /90 et le recalcul idempotent.
- Build WinUI x64 : **réussi**.
- Non vérifié : le rendu réel de l'écran et du graphique (application non lancée).

## Message de commit
```
feat(performances): historique et évolution des performances joueur

- Ajoute IPerformanceHistoryService / PerformanceHistoryService :
  historique match par match, synthèse par saison, courbes d'évolution,
  comparaison par 90 minutes et recalcul de PlayerSeasonStats
- Garde séparées statistiques objectives et notes subjectives
  (seules les évaluations actuelles sont prises en compte)
- Ajoute PerformanceChart : courbe, moyenne mobile et moyenne de période
- Ajoute la page « Historique & Évolution » et sa route de navigation
- Ajoute 6 tests sur l'historique des performances
```
