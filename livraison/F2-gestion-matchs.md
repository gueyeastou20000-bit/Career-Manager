# F2 — Interface de gestion des matchs

Prérequis : **F1 appliquée**. Archive : `F2-gestion-matchs.zip` (19 fichiers). Extraire à la racine du dépôt en remplaçant les fichiers existants.

## Objectif
Liste des matchs avec filtres, fiche détaillée d'un match, création / modification / suppression et gestion des états (programmé, en cours, terminé, reporté, annulé).

## Fichiers

### Nouveaux — services (sans dépendance WinUI, testables)
| Fichier | Rôle |
|---|---|
| `Services/Matches/IMatchService.cs` | **Interface publique** pour les autres modules |
| `Services/Matches/MatchService.cs` | Implémentation (validation avant tout enregistrement) |
| `Services/Matches/MatchRules.cs` | Règles : saison `AAAA/AAAA` ou `AAAA`, formation `4-3-3` (10 joueurs de champ), score selon l'état, transitions d'état |
| `Services/Matches/MatchOverview.cs` | Match + noms/logos de la compétition et des clubs |
| `Services/Matches/MatchLabels.cs` | Libellés français (états, événements, rôles) |
| `Services/Matches/MatchValidationException.cs` | Erreurs métier (liste de messages) |

### Nouveaux — interface
| Fichier | Rôle |
|---|---|
| `Pages/MatchesPage.xaml(.cs)` | Liste + filtres championnat, saison, club, équipe, période (du/au), état |
| `Pages/MatchDetailPage.xaml(.cs)` | En-tête (logos, équipes, score, état, date, stade, compétition), informations générales, actions, onglets (`Pivot`) |
| `Components/MatchUi.cs` | Aides d'affichage : logo (ou initiale si pas de fichier), couleur d'état, champs de formulaire, boîte d'erreur |
| `Components/MatchFormDialog.cs` | Formulaire de création / modification |
| `Components/MatchStatusDialog.cs` | Changement d'état (seules les transitions autorisées sont proposées) |
| `tests/.../MatchManagementTestSuite.cs` | 6 tests |

### Modifiés
| Fichier | Modification |
|---|---|
| `Services/Navigation/NavigationCatalog.cs` | **+1 route** `Matches` (« Matchs », section Scouting, rôles staff) — procédure de `docs/INTEGRATION.md` |
| `Services/Navigation/NavigationService.cs` | **+1 entrée** `["Matches"] = typeof(MatchesPage)` |
| `App.xaml.cs` | Ajout de `App.MatchService` |
| `tests/.../Carreer_manager.RepositoryTests.csproj` | Inclusion de `Services/Matches/**` (services sans WinUI) |
| `tests/.../Program.cs` | Appel de `MatchManagementTestSuite.Run(Check)` |

## Règles métier
- Transitions autorisées : Programmé → En cours / Terminé / Reporté / Annulé ; En cours → Terminé / Reporté / Annulé ; Reporté → Programmé / Annulé. **Terminé et Annulé sont définitifs** (sauf correction du score d'un match terminé).
- Programmé, reporté, annulé : pas de score. En cours, terminé : score des deux équipes obligatoire.
- La compétition et les clubs doivent exister ; les deux clubs doivent être différents.
- Un match possédant des évaluations ne peut pas être supprimé (historique protégé).
- Un match passé peut être créé directement à l'état « Terminé » avec son score.

## Points à signaler à l'équipe
- **Navigation** : je n'ai pas modifié la structure, seulement ajouté une route et sa page, comme le prévoit `INTEGRATION.md`. La fiche détaillée est ouverte depuis la liste avec `Frame.Navigate(typeof(MatchDetailPage), matchId)` (ce n'est pas une route du menu).
- La route existante `PitchMap` (« Analyse Terrain ») reste sur `PlaceholderPage` : la visualisation du terrain est un onglet de la fiche match (F6).
- La création d'un match nécessite qu'au moins une compétition et deux clubs existent (modules championnats / clubs). Sinon un message l'explique.
- Les logos sont lus depuis `Clubs.LogoPath` (chemin de fichier) ; sans fichier, une initiale est affichée.

## Vérification
- Tests : **113 réussis, 0 échec**.
- `dotnet build Carreer_manager/Carreer_manager.csproj -p:Platform=x64` : **réussi, 0 avertissement**.
- Non vérifié : l'affichage réel à l'écran (application non lancée).

## Message de commit
```
feat(matchs): liste, fiche détaillée et cycle de vie des matchs

- Ajoute IMatchService / MatchService : création, modification,
  suppression, changement d'état et recherche filtrée
- Valide saison, formations, clubs, score selon l'état et transitions
  (terminé et annulé définitifs, match évalué non supprimable)
- Ajoute MatchesPage : filtres championnat, saison, club, équipe,
  période et état
- Ajoute MatchDetailPage : logos, équipes, score, état, date, stade,
  compétition et informations générales
- Ajoute la route « Matchs » (section Scouting, rôles staff)
- Ajoute 6 tests de gestion des matchs
```
