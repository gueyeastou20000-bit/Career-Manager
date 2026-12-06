# F8 — Import CSV / JSON et validation de cohérence

Prérequis : **F1 à F7 appliquées**. Archive : `F8-import-csv-json.zip` (13 fichiers). Extraire à la racine du dépôt en remplaçant les fichiers existants.

## Objectif
Importer des matchs, des statistiques collectives, des performances de joueurs et des événements depuis un fichier JSON ou CSV, avec les mêmes contrôles de cohérence que la saisie manuelle. **Tout le fichier est validé avant l'écriture, puis l'écriture se fait en une seule transaction : tout ou rien.**

## Fichiers

### Nouveaux
| Fichier | Rôle |
|---|---|
| `Services/Matches/IMatchImportService.cs` | **Interface publique** : `Validate` (sans écriture), `Import`, modèles JSON/CSV |
| `Services/Matches/MatchImportService.cs` | Lecture, résolution des références, validation complète |
| `Services/Matches/MatchImportModels.cs` | Rapport (`MatchImportReport`, `MatchImportIssue`) et structure du JSON |
| `Services/Matches/CsvTable.cs` | Lecteur CSV : séparateur `;` ou `,`, guillemets, champs sur plusieurs lignes |
| `Data/Repositories/Contracts/IMatchImportWriter.cs` | Contrat d'écriture atomique |
| `Data/Repositories/SQLite/SqliteMatchImportWriter.cs` | Une transaction SQLite, avec les méthodes `internal static Insert` des repositories de F1 |
| `Models/MatchImportBatch.cs` | Données validées d'un match à écrire |
| `Components/MatchImportDialog.cs` | Fenêtre d'import : chemin du fichier ou contenu collé, modèles, « Vérifier », « Importer » |
| `tests/.../MatchImportTestSuite.cs` | 6 tests |

### Modifiés
| Fichier | Modification |
|---|---|
| `Pages/MatchesPage.xaml(.cs)` | Bouton « Importer » dans l'en-tête de la liste des matchs |
| `App.xaml.cs` | Ajout de `App.MatchImportService` |
| `tests/.../Program.cs` | Appel de `MatchImportTestSuite.Run(Check)` |

Aucune migration ni aucun changement de schéma.

## Formats acceptés
Des modèles sont disponibles dans la fenêtre d'import (« Insérer un modèle ») et via `JsonTemplate` / `GetCsvTemplate(...)`.

- **JSON** : `{ "matches": [ ... ] }` ou directement un tableau. Chaque match peut contenir `teamStats`, `performances` et `events`.
  - **Sans `matchId`**, le match est créé.
  - **Avec `matchId`**, un match existant est complété ; ses informations générales ne sont pas modifiées.
- **CSV** : le type est détecté d'après l'en-tête.
  - **Matchs** : colonnes `homeClub`, `awayClub`, `kickoff`…
  - **Performances** : colonnes `matchId`, `player`, `minutes`…
  - **Événements** : colonnes `matchId`, `minute`, `type`…
- **Références** :
  - compétition, clubs et joueurs sont désignés par **identifiant** ou **nom exact** (insensible à la casse). Un nom ambigu est refusé : il faut alors utiliser l'identifiant ;
  - les joueurs sont résolus via `IPlayerRepository` ; les compétitions et clubs via `IMatchService` (lecteur provisoire de F1).
- **Valeurs** :
  - états, équipes et types d'événement acceptent le nom technique (`Finished`, `Home`, `Goal`), le libellé français (`Terminé`, `Domicile`) ou le numéro ;
  - les dates sont en ISO 8601 (`2025-09-14T15:00:00+02:00`) ou au format `jj/mm/aaaa hh:mm`. Une date avec « / » est toujours lue jour/mois ;
  - les décimales s'écrivent avec un point ou une virgule. Une cellule vide pour xG ou distance signifie « donnée indisponible », pas 0.

## Contrôles effectués avant toute écriture
- **Matchs** : règles de F2 (saison, formation, score selon l'état, clubs différents). Un **doublon** (mêmes clubs, même date, en base ou dans le fichier) est refusé.
- **Statistiques collectives** :
  - règles de F4, dont la possession totale de 100 % ;
  - une seule fiche par équipe et par match ;
  - pour un match existant, les nouvelles fiches remplacent les anciennes (un avertissement le signale).
- **Performances** :
  - règles de F4 ;
  - un joueur ne figure qu'une fois par match. Une performance déjà en base est refusée : il faut la modifier depuis la fiche match ;
  - la date et l'adversaire sont déduits du match.
- **Événements** :
  - règles de F3 ;
  - la chronologie est contrôlée sur l'ensemble des événements, ceux déjà en base et ceux du fichier (second jaune, joueur expulsé ou remplacé…) ;
  - un joueur ne peut pas agir pour l'équipe adverse.
- Les statistiques, performances et événements ne sont acceptés que pour un match **en cours ou terminé**.
- **Avertissements**, non bloquants : buts des événements différents du score, buts des joueurs supérieurs au score.
- Chaque anomalie est localisée : « Ligne 4 » en CSV, « Match 2 · performance 3 » en JSON.

## Limites connues
- Les actions spatiales du terrain (F6, `PitchEvents`) ne sont pas importées. Pour les ajouter : une liste dans `PerformanceImportItem` et un appel à `SqlitePitchEventRepository.Insert` dans le writer.
- **Sélection du fichier** : on saisit un chemin ou on colle le contenu. Un sélecteur Windows (`FileOpenPicker`) a besoin du handle de la fenêtre principale, qui n'est pas exposé par `App` ; je n'ai pas modifié la structure de la fenêtre pour cela. Le sélecteur pourra être branché quand le shell exposera ce handle.
- Taille maximale : 5 millions de caractères.

## Vérification
- Tests : **148 réussis, 0 échec**. Ils couvrent :
  - l'import JSON complet ;
  - un fichier avec une erreur, où rien n'est écrit ;
  - l'annulation de la transaction en cas d'échec SQLite ;
  - le CSV de performances (virgule décimale, guillemets, doublons) ;
  - le CSV d'événements, avec la chronologie contrôlée par rapport à l'existant ;
  - le CSV de matchs (doublons, date jour/mois, en-tête inconnu, JSON invalide).
- Build WinUI x64 : **réussi**.
- Non vérifié : l'affichage réel de la fenêtre d'import (application non lancée).

## Message de commit
```
feat(import): import CSV/JSON des données de match avec validation

- Ajoute IMatchImportService / MatchImportService : lecture JSON et CSV
  (matchs, statistiques collectives, performances, événements),
  résolution des références par identifiant ou nom exact
- Valide l'intégralité du fichier avant écriture avec les règles existantes
  (doublons, chronologie, cohérence des statistiques) et localise les erreurs
- Ajoute SqliteMatchImportWriter : écriture en une transaction (tout ou rien)
- Ajoute la fenêtre d'import et le bouton « Importer » sur la liste des matchs
- Ajoute 6 tests sur l'import
```
