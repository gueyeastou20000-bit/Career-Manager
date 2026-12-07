# Note à l'équipe — Module Match & Performance Analysis (membre 4)

Référence de départ : `main @ 0f6189b`. Livré en 8 étapes (F1 à F8), chacune avec son archive, sa documentation et son message de commit, à appliquer dans l'ordre. **Aucun commit ni push n'a été fait.**

État final : **148 tests réussis, 0 échec** (95 au départ). Build WinUI x64 réussi. L'application n'a pas été lancée : le rendu visuel des écrans reste à vérifier.

---

## 1. Changements de structure à valider ensemble

### 1.1 Schéma SQLite — migration versionnée n° 2 ⚠️ à coordonner
- Nouvelle migration `Data/Migrations/MatchPerformanceSchemaMigration.cs`, **`Version = 2`**. Si un autre membre prépare aussi une migration 2, il faut **s'accorder sur la numérotation** avant le merge.
- `DatabaseInitializer.cs` : **une seule ligne ajoutée**, l'enregistrement de `new MatchPerformanceSchemaMigration()`. Aucune table n'est créée dans ce fichier, conformément à la consigne.
- **Nouvelles tables :**
  - `Matches` : clés étrangères vers `Leagues` et `Clubs`, en `RESTRICT` ;
  - `MatchTeamStats` : une ligne par match et par équipe ;
  - `MatchEvents` : chronologie, séquence unique par match ;
  - `PlayerMatchRatings` : clés étrangères vers `Matches`, `Players` (`CASCADE`) et `Users` (`RESTRICT`).
- **Colonnes ajoutées** (aucune colonne existante n'est supprimée ni renommée) :
  - `MatchPerformances` : `MatchId`, `TeamSide`, `IsStarter`, `Position`, `ShirtNumber`, `FormationX/Y`, `Shots`, `ShotsOnTarget`, `PassesCompleted`, `PassesAttempted`, `Interceptions`, `Tackles`, `DuelsWon`, `DuelsTotal`, `HasExpectedGoals`, `HasDistance`, et un index unique (match, joueur) ;
  - `PitchEvents` : `Minute`, `IsSuccessful`, `ExpectedGoals`.
- Les données existantes de `MatchPerformances` restent valides : `MatchId` nul signifie « performance historique ».

### 1.2 Modèles existants du module modifiés (propriété du membre 4)
- `MatchPerformance` :
  - nouveaux champs de composition et de statistiques ;
  - ⚠️ **`ExpectedGoals` et `DistanceKm` passent de `double` à `double?`**, pour distinguer « donnée indisponible » de 0. Tout code d'un autre module qui lit ces champs doit gérer `null`.
- `PitchEvent` : champs facultatifs `Minute`, `IsSuccessful` et `ExpectedGoals`.
- `Player` n'a **pas** été modifié ; tous les accès aux joueurs passent par `IPlayerRepository`.

### 1.3 Accès provisoire aux ligues et clubs ⚠️
Aucun repository n'existe encore pour les ligues et les clubs. J'ai donc ajouté un lecteur **en lecture seule** : `IMatchReferenceDataReader` / `SqliteMatchReferenceDataReader`. C'est la seule lecture SQL de tables appartenant à d'autres modules. **À remplacer** par les interfaces des modules championnats et clubs dès qu'elles existent ; seule l'implémentation est à changer.

### 1.4 Authentification ⚠️
Il n'y a pas encore d'utilisateur authentifié. Les notes subjectives passent donc par un port, `IMatchEvaluatorProvider`. L'implémentation par défaut, `UnavailableMatchEvaluatorProvider`, ne renvoie aucun utilisateur, et l'écran désactive la saisie des notes. **Membre 3 (identité)** : il suffit de fournir un adaptateur qui renvoie l'utilisateur connecté et son rôle, puis de le brancher dans `App.xaml.cs` (`App.MatchEvaluators`). Seuls les rôles Scout, VideoAnalyst et Manager peuvent évaluer.

### 1.5 Navigation
- `NavigationCatalog.cs` : 2 routes ajoutées dans l'espace Scouting, pour les rôles staff :
  - `Matches` « Matchs » ;
  - `PerformanceHistory` « Historique & Évolution ».
- `NavigationService.cs` : les 2 pages correspondantes.
- Les pages provisoires des autres membres (`Players`, `PitchMap`, `MyStats`…) n'ont **pas** été touchées. La page `PerformanceHistoryPage` accepte un `Guid` de joueur en paramètre : la fiche joueur peut l'ouvrir directement.

### 1.6 `App.xaml.cs`
Ajouts uniquement, dans un bloc commenté « Module Match & Performance Analysis » :
- les repositories du module ;
- les services publics : `MatchService`, `MatchEventService`, `MatchStatisticsService`, `PlayerRatingService`, `MatchAnalysisService`, `PerformanceHistoryService`, `MatchImportService` ;
- le port `MatchEvaluators`.

### 1.7 Projet de tests
- `Carreer_manager.RepositoryTests.csproj` : ajout de `Services\Matches\**` à la compilation. Ces services n'ont aucune dépendance WinUI.
- `Program.cs` : 8 suites ajoutées en fin de liste.

---

## 2. Interfaces publiques offertes aux autres modules
| Interface | Usage |
|---|---|
| `IMatchService` | Recherche, consultation, création et changement d'état des matchs |
| `IMatchEventService` | Chronologie et événements d'un match |
| `IMatchStatisticsService` | Statistiques collectives et individuelles (objectives) |
| `IPlayerRatingService` | Évaluations subjectives : historique conservé, révisions chaînées |
| `IMatchAnalysisService` | Données du terrain tactique |
| `IPerformanceHistoryService` | Historique joueur, évolution, valeurs /90, **données de comparaison** (`Compare`) |
| `IMatchImportService` | Import CSV/JSON validé et atomique |

Principe constant : les **statistiques objectives** (`MatchPerformance`, `MatchTeamStats`) et les **évaluations subjectives** (`PlayerMatchRating`) restent dans des tables et des services distincts.

---

## 3. Fichiers existants modifiés (8)
`App.xaml.cs` · `Data/DatabaseInitializer.cs` · `Models/MatchPerformance.cs` · `Models/PitchEvent.cs` · `Services/Navigation/NavigationCatalog.cs` · `Services/Navigation/NavigationService.cs` · `tests/.../Carreer_manager.RepositoryTests.csproj` · `tests/.../Program.cs`

Tous les autres fichiers sont nouveaux et propres au module.

## 4. Points ouverts
1. Valider le numéro de migration (2) avec les autres membres.
2. Remplacer le lecteur provisoire des ligues et clubs par les interfaces des modules concernés.
3. Brancher l'adaptateur d'authentification sur `IMatchEvaluatorProvider`.
4. Exposer le handle de la fenêtre principale pour proposer un sélecteur de fichier Windows dans l'import (aujourd'hui : chemin saisi ou contenu collé).
5. Vérifier visuellement les écrans dans l'application.
