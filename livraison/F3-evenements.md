# F3 — Déroulement et événements du match

Prérequis : **F1 et F2 appliquées**. Archive : `F3-evenements.zip` (12 fichiers). Extraire à la racine du dépôt en remplaçant les fichiers existants.

## Objectif
Enregistrer et afficher le fil chronologique d'un match : début / mi-temps / reprise / fin, buts et passes décisives, buts contre son camp, penaltys marqués ou manqués, cartons jaunes et rouges (dont second jaune), remplacements, occasions importantes, blessures, prolongations et tirs au but.

## Fichiers

### Nouveaux
| Fichier | Rôle |
|---|---|
| `Services/Matches/IMatchEventService.cs` | **Interface publique** : fil, joueurs sélectionnables, score reconstitué, avertissements, ajout / modification / suppression |
| `Services/Matches/MatchEventService.cs` | Implémentation ; joueurs lus **uniquement via `IPlayerRepository`** |
| `Services/Matches/MatchEventRules.cs` | Règles de cohérence (voir ci-dessous) |
| `Services/Matches/MatchTimelineEntry.cs` | Événement + noms du joueur, du passeur / entrant et de l'équipe |
| `Components/MatchTimelinePanel.xaml(.cs)` | Onglet « Chronologie » de la fiche match |
| `Components/MatchEventDialog.cs` | Saisie d'un événement (les champs s'adaptent au type) |
| `tests/.../MatchEventTestSuite.cs` | 6 tests |

### Modifiés
| Fichier | Modification |
|---|---|
| `Pages/MatchDetailPage.xaml` | Ajout de l'onglet « Chronologie » |
| `Pages/MatchDetailPage.xaml.cs` | `LoadAnalysisTabs` charge le panneau |
| `App.xaml.cs` | Ajout de `App.MatchEventService` |
| `tests/.../Program.cs` | Appel de `MatchEventTestSuite.Run(Check)` |

## Règles de cohérence
- Chaque événement est rattaché à un match ; joueur principal et joueur associé (passeur ou entrant) facultatifs selon le type.
- **Chronologie conservée** : tri par minute, temps additionnel, puis numéro de séquence attribué à l'enregistrement.
- Temps additionnel uniquement à 45', 90', 105' ou 120' (affiché `90+3'`).
- Événements de déroulement (coup d'envoi, mi-temps…) : ni équipe ni joueur.
- But, carton, penalty, remplacement, blessure : joueur obligatoire ; remplacement : joueur entrant obligatoire.
- Second jaune seulement après un premier jaune ; aucune action après une expulsion ou après être sorti ; un entrant n'entre qu'une fois.
- Un joueur ayant une performance pour une équipe ne peut pas être attribué à l'autre.
- Saisie possible uniquement pour un match en cours ou terminé.
- **But contre son camp** : `Side` et `PlayerId` désignent l'équipe et le joueur fautifs ; le but est compté pour l'adversaire.
- Le score reconstitué à partir des buts est comparé au score officiel : un avertissement s'affiche en cas d'écart (le score officiel n'est jamais modifié automatiquement).

## Points à signaler à l'équipe
- Deux notions d'événement coexistent, sans recouvrement :
  - `MatchEvent` (nouveau) : fil chronologique du match (arbitrage, faits de jeu).
  - `PitchEvent` (existant) : actions spatiales d'un joueur (tirs, passes clés…) rattachées à sa performance, utilisées par le terrain (F6).
- La liste des joueurs proposés vient de `IPlayerRepository.GetByClubId` (effectif du club) et des joueurs déjà présents dans les performances du match.

## Vérification
- Tests : **119 réussis, 0 échec**.
- Build WinUI x64 : **réussi**.
- Non vérifié : l'affichage réel à l'écran.

## Message de commit
```
feat(matchs): enregistrement des événements et chronologie du match

- Ajoute IMatchEventService / MatchEventService : buts, passes décisives,
  CSC, penaltys, cartons, remplacements, occasions, blessures, début/fin
- Conserve la chronologie (minute, temps additionnel, séquence)
- Contrôle la cohérence : second jaune, expulsion, joueur remplacé,
  équipe du joueur, match en cours ou terminé
- Reconstitue le score depuis les buts et signale les écarts
- Ajoute l'onglet « Chronologie » de la fiche match
- Ajoute 6 tests sur les événements
```
