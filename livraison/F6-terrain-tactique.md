# F6 — Interface visuelle d'analyse du match (terrain tactique)

Prérequis : **F1 à F5 appliquées**. Archive : `F6-terrain-tactique.zip` (15 fichiers). Extraire à la racine du dépôt en remplaçant les fichiers existants.

## Objectif
Onglet « Terrain » de la fiche match : représentation graphique du terrain, formations des deux équipes, joueurs positionnés, événements à leur emplacement, tirs / passes clés / autres actions, et statistiques comparatives des deux équipes. Conçu pour accueillir des analyses plus avancées.

## Fichiers

### Nouveaux
| Fichier | Rôle |
|---|---|
| `Services/Matches/IMatchAnalysisService.cs` | **Interface publique** : données du terrain, ajout/suppression d'actions, position dans la formation |
| `Services/Matches/MatchAnalysisService.cs` | Implémentation (conversion des repères, validation) |
| `Services/Matches/FormationLayout.cs` | Positions par défaut des titulaires selon la formation (`4-3-3`, `4-2-3-1`…) |
| `Services/Matches/MatchPitchModels.cs` | `MatchPitchData`, `PitchPlayer`, `PitchAction`, `PitchEventMarker`, couches `PitchLayers` |
| `Components/PitchView.xaml(.cs)` | Terrain dessiné à l'échelle (105 × 68 m), couches combinables, clic sur le terrain |
| `Components/MatchPitchPanel.xaml(.cs)` | Onglet : couches, filtre par équipe, comparaison des équipes, liste des actions |
| `Components/PitchActionDialog.cs` | Saisie d'une action (tir, passe clé, dribble, récupération, tacle, interception…) |
| `tests/.../MatchAnalysisTestSuite.cs` | 4 tests |

### Modifiés
| Fichier | Modification |
|---|---|
| `Components/MatchEventDialog.cs` (livré en F3) | Ajout des coordonnées X/Y facultatives d'un événement, pour l'afficher sur le terrain |
| `Pages/MatchDetailPage.xaml(.cs)` | Ajout de l'onglet « Terrain » |
| `App.xaml.cs` | Ajout de `App.MatchAnalysisService` |
| `tests/.../Program.cs` | Appel de `MatchAnalysisTestSuite.Run(Check)` |

## Conventions de coordonnées
- Saisie et stockage dans le **repère de l'équipe** : X de 0 (son but) à 100 (but adverse), Y de 0 à 100 dans la largeur.
- Affichage : l'équipe à domicile attaque vers la droite, l'équipe extérieure vers la gauche (miroir automatique).
- Formations : chaque équipe est affichée dans sa moitié. Une position enregistrée (`FormationX/Y`) est prioritaire ; sinon la position découle de la formation du match et du poste (GK, CB, CM, ST…).

## Affichage
- Couches : formations, tirs, passes clés, autres actions, événements du fil (but, carton…). Filtre : les deux équipes / domicile / extérieur.
- Tirs : jaune = cadré, rouge = manqué, taille du point proportionnelle au xG. Passes clés en pointillés violets. Info-bulle sur chaque élément.
- Statistiques comparatives des deux équipes à côté du terrain (réutilise F4).

## Extension prévue
Pour une nouvelle analyse (heatmap, réseau de passes, zones de pressing…) : ajouter les données dans `MatchPitchData` (service) et une couche `PitchLayers` dessinée dans `PitchView.Render`. Les écrans existants n'ont pas à changer.

## Vérification
- Tests : **136 réussis, 0 échec** (emplacements de formation, miroir, conversion des coordonnées, validations xG / bornes).
- Build WinUI x64 : **réussi**.
- Non vérifié : le rendu graphique réel à l'écran (application non lancée pour ne pas migrer la base locale de la machine).

## Message de commit
```
feat(matchs): terrain tactique et visualisation des actions

- Ajoute IMatchAnalysisService / MatchAnalysisService : données du terrain,
  actions spatiales et positions dans la formation
- Ajoute FormationLayout : placement des titulaires selon la formation
- Ajoute PitchView : terrain à l'échelle, formations, tirs (taille = xG),
  passes clés, autres actions et événements localisés, par couches
- Ajoute l'onglet « Terrain » avec comparaison des deux équipes
- Permet de localiser un événement du fil sur le terrain
- Ajoute 4 tests sur le terrain tactique
```
