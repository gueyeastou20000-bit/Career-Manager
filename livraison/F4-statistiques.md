# F4 — Statistiques des matchs

Prérequis : **F1 à F3 appliquées**. Archive : `F4-statistiques.zip` (16 fichiers). Extraire à la racine du dépôt en remplaçant les fichiers existants.

## Objectif
Enregistrer et afficher les statistiques **objectives** collectives et individuelles, consultables par match et par joueur, avec une vue ramenée à 90 minutes.

- Collectives : possession, tirs, tirs cadrés, corners, fautes, passes réussies, précision des passes (calculée), duels remportés.
- Individuelles : minutes, buts, passes décisives, tirs (cadrés), passes réussies / tentées, passes progressives, interceptions, tacles, duels gagnés / disputés, distance parcourue, xG (si disponibles).

## Fichiers

### Nouveaux
| Fichier | Rôle |
|---|---|
| `Services/Matches/IMatchStatisticsService.cs` | **Interface publique** : stats collectives, stats individuelles par match et par joueur, avertissements |
| `Services/Matches/MatchStatisticsService.cs` | Implémentation (joueurs via `IPlayerRepository`) |
| `Services/Matches/PerformanceRules.cs` | Contrôles de cohérence avant enregistrement |
| `Services/Matches/StatTotals.cs` | Cumul de performances (réutilisé par l'historique F7) |
| `Services/Matches/Per90Stats.cs` | Normalisation sur 90 minutes |
| `Services/Matches/MatchStatisticsModels.cs` | `MatchTeamStatistics`, `TeamStatComparison`, `PlayerMatchStatLine` |
| `Components/MatchStatisticsPanel.xaml(.cs)` | Onglet « Statistiques » : barres comparatives + tableau par équipe, bascule brut / par 90 min |
| `Components/TeamStatsDialog.cs` | Saisie des stats collectives des deux équipes |
| `Components/PlayerPerformanceDialog.cs` | Saisie des stats d'un joueur |
| `Components/PlayerStatRow.cs` | Ligne d'affichage du tableau |
| `tests/.../MatchStatisticsTestSuite.cs` | 6 tests |

### Modifiés
| Fichier | Modification |
|---|---|
| `Pages/MatchDetailPage.xaml(.cs)` | Ajout de l'onglet « Statistiques » |
| `App.xaml.cs` | Ajout de `App.MatchStatisticsService` |
| `tests/.../Program.cs` | Appel de `MatchStatisticsTestSuite.Run(Check)` |

## Règles
- Saisie uniquement pour un match en cours ou terminé ; une seule performance par joueur et par match (mise à jour si elle existe).
- Refusés : valeurs négatives, tirs cadrés > tirs, passes réussies > tentées, duels gagnés > disputés, statistiques sans temps de jeu, minutes > 130, distance > 20 km, xG hors 0–10, possession des deux équipes ≠ 100 % (tolérance 1 point).
- Date et adversaire de la performance sont dérivés du match (pas de double saisie).
- Champ vide = donnée **non disponible** (xG, distance, stats collectives), différent de 0.
- Avertissements affichés (sans blocage) : buts des joueurs supérieurs au score de l'équipe, plus de 11 titulaires.

## Normalisation sur 90 minutes
`valeur × 90 / minutes jouées`, arrondie au centième. Pour le xG et la distance, seules les minutes des matchs où la donnée existe sont prises en compte (évite de sous-estimer un joueur dont une partie des matchs n'a pas de xG). Un indicateur `IsReliable` signale un échantillon inférieur à 270 minutes.

## Séparation objectif / subjectif
Cet onglet et ce service ne manipulent **que** des statistiques mesurées. Les notes d'analystes arrivent en F5, dans un service, une table et un onglet distincts.

## Vérification
- Tests : **125 réussis, 0 échec**.
- Build WinUI x64 : **réussi**.
- Non vérifié : l'affichage réel à l'écran.

## Message de commit
```
feat(matchs): statistiques collectives et individuelles

- Ajoute IMatchStatisticsService / MatchStatisticsService : saisie et
  consultation des stats collectives et individuelles, par match et
  par joueur
- Contrôle la cohérence (bornes, tirs cadrés, passes, duels, possession)
  et signale buts/score incohérents
- Ajoute StatTotals et Per90Stats : cumul et normalisation sur 90 minutes
  (xG et distance sur les seules minutes où la donnée existe)
- Ajoute l'onglet « Statistiques » : barres comparatives et tableau
  individuel brut ou par 90 minutes
- Ajoute 6 tests sur les statistiques
```
