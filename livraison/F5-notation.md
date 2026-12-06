# F5 — Évaluation et notation des joueurs

Prérequis : **F1 à F4 appliquées**. Archive : `F5-notation.zip` (13 fichiers). Extraire à la racine du dépôt en remplaçant les fichiers existants.

## Objectif
Permettre à un analyste ou un scout de noter chaque joueur après un match, avec commentaires et observations, conserver tout l'historique, et afficher les notes dans la fiche du match — **séparément** des statistiques objectives.

| Critère | Évaluation |
|---|---|
| Technique | Qualité technique |
| Tactique | Compréhension du jeu |
| Physique | Endurance et intensité |
| Mental | Concentration et comportement |
| Collectif | Contribution à l'équipe |
| Global | Note générale du match |

## Fichiers

### Nouveaux
| Fichier | Rôle |
|---|---|
| `Services/Matches/IPlayerRatingService.cs` | **Interface publique** : noter, réviser, consulter par match / par joueur, synthèse |
| `Services/Matches/PlayerRatingService.cs` | Implémentation |
| `Services/Matches/RatingCalculator.cs` | Méthode de calcul de la note globale + validation des notes |
| `Services/Matches/PlayerRatingModels.cs` | `PlayerRatingView` (historique), `PlayerRatingSummary` (moyennes) |
| `Services/Matches/IMatchEvaluatorProvider.cs` | **Point d'intégration avec l'authentification** + implémentation par défaut « aucune identité » |
| `Components/MatchRatingsPanel.xaml(.cs)` | Onglet « Notes » : synthèse, historique, révision |
| `Components/RatingDialog.cs` | Saisie (aperçu en direct de la note globale) |
| `tests/.../PlayerRatingTestSuite.cs` | 7 tests |

### Modifiés
| Fichier | Modification |
|---|---|
| `Pages/MatchDetailPage.xaml(.cs)` | Ajout de l'onglet « Notes » |
| `App.xaml.cs` | Ajout de `App.MatchEvaluators` et `App.PlayerRatingService` |
| `tests/.../Program.cs` | Appel de `PlayerRatingTestSuite.Run(Check)` |

## Méthode de notation
- Notes de **0 à 10 par pas de 0,5** pour chaque critère.
- Note globale **calculée** par défaut : moyenne pondérée des 5 critères (20 % chacun), arrondie au dixième. Les pondérations sont paramétrables dans `RatingCalculator` (total = 1).
- Ou note globale **saisie** par l'évaluateur (méthode `Manual`) ; la méthode utilisée est enregistrée avec la note.

## Règles
- **Auteur et date conservés** : l'auteur, son rôle et la date sont fixés par le service à partir de l'utilisateur authentifié ; les valeurs transmises par l'appelant sont ignorées.
- Rôles autorisés à évaluer : Scout, Analyste vidéo, Manager.
- Uniquement pour un match **terminé**, et pour un joueur présent dans les statistiques du match.
- **Historique** : aucune suppression ni modification ; une révision crée une nouvelle évaluation liée à la précédente (`SupersedesRatingId`). Seul l'auteur peut réviser, et uniquement la version la plus récente. La synthèse ne prend en compte que les versions actuelles.

## ⚠ Point à coordonner — authentification (membre 3)
Il n'existe pas encore de module d'authentification. Je n'ai **pas** utilisé le rôle choisi dans la barre de `MainWindow` comme identité (ce n'est pas une preuve d'authentification, cf. `docs/IDENTITY_INTEGRATION_CONTRACT.md`), ni le contrat IA du membre 5.
- Contrat minimal : `IMatchEvaluatorProvider.GetCurrentEvaluator()` → `MatchEvaluator(UserId, Role, DisplayName)`.
- Implémentation actuelle : `UnavailableMatchEvaluatorProvider` (retourne null) → l'onglet **affiche** les notes mais **désactive la création** avec un message explicatif.
- À l'intégration : remplacer l'instanciation de `App.MatchEvaluators` par un adaptateur vers le module d'authentification. Aucun autre changement nécessaire.
- L'auteur est affiché par rôle + début d'identifiant, faute de repository `Users` ; le nom pourra être résolu quand ce repository existera.

## Vérification
- Tests : **132 réussis, 0 échec** (dont refus sans identité, auteur imposé par l'identité, révision par un autre auteur refusée, statistiques inchangées par une évaluation).
- Build WinUI x64 : **réussi**.
- Non vérifié : l'affichage réel à l'écran ; la création de notes dans l'application elle-même attend l'adaptateur d'authentification.

## Message de commit
```
feat(matchs): évaluation et notation des joueurs après un match

- Ajoute IPlayerRatingService / PlayerRatingService : technique,
  tactique, physique, mental, collectif et note globale (0 à 10)
- Note globale calculée par moyenne pondérée ou saisie manuellement,
  méthode enregistrée
- Auteur, rôle et date imposés par l'identité authentifiée
  (IMatchEvaluatorProvider, à relier au module d'authentification)
- Historique conservé : évaluations immuables, révisions chaînées
- Ajoute l'onglet « Notes » : synthèse par joueur et historique
- Ajoute 7 tests sur la notation
```
