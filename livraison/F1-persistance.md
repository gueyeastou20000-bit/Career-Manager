# F1 — Persistance du module Match & Performance

Base : `main` @ `0f6189b`. Archive : `F1-persistance.zip` (33 fichiers, chemins relatifs à la racine du dépôt). Extraire à la racine du dépôt en remplaçant les fichiers existants.

## Objectif
Créer les modèles, la migration SQLite et les repositories du domaine matchs / événements / statistiques / évaluations. Aucune interface graphique dans cette étape.

## Fichiers

### Nouveaux
| Fichier | Rôle |
|---|---|
| `Enums/MatchStatus.cs` | Programmé, en cours, terminé, reporté, annulé |
| `Enums/TeamSide.cs` | Domicile / extérieur |
| `Enums/MatchEventType.cs` | Coup d'envoi, mi-temps, fin, but, CSC, penalty marqué/manqué, cartons, remplacement, occasion, blessure… |
| `Enums/RatingMethod.cs` | Note globale calculée (moyenne pondérée) ou saisie manuellement |
| `Models/Match.cs` | Match rattaché à une compétition, une saison et deux clubs/équipes |
| `Models/MatchSearchCriteria.cs` | Filtres : championnat, saison, club, équipe, période, statut |
| `Models/MatchEvent.cs` | Événement chronologique (minute, temps additionnel, séquence) |
| `Models/MatchTeamStats.cs` | Statistiques collectives (null = donnée non disponible) |
| `Models/PlayerMatchRating.cs` | Évaluation subjective (auteur, rôle, date, 5 critères + note globale) |
| `Models/MatchReferences.cs` | Vues en lecture seule `CompetitionReference`, `ClubReference` |
| `Data/Migrations/MatchPerformanceSchemaMigration.cs` | **Migration 2** |
| `Data/Repositories/Contracts/IMatchRepository.cs` … `IMatchReferenceDataReader.cs` | 7 contrats publics |
| `Data/Repositories/SQLite/Sqlite*.cs` + `MatchSqliteValues.cs` | Implémentations (toutes via `DatabaseConnectionFactory`) |
| `tests/.../MatchTestFixture.cs`, `MatchPersistenceTestSuite.cs` | 12 tests |

### Modifiés
| Fichier | Modification |
|---|---|
| `Models/MatchPerformance.cs` | Ajout `MatchId`, composition (côté, titulaire, poste, numéro, position dans la formation) et statistiques détaillées. `ExpectedGoals` et `DistanceKm` deviennent `double?` (null = non disponible). |
| `Models/PitchEvent.cs` | Ajout `Minute`, `IsSuccessful`, `ExpectedGoals` (facultatifs) |
| `Data/DatabaseInitializer.cs` | **Une ligne** : enregistrement de `new MatchPerformanceSchemaMigration()` dans la liste des migrations. Aucune table créée dans ce fichier. |
| `App.xaml.cs` | Ajout des repositories du module (ajouts seulement) |
| `tests/.../Program.cs` | Appel de `MatchPersistenceTestSuite.Run(Check)` |

## Schéma SQLite — migration 2 (⚠ à annoncer à l'équipe)
Nouvelles tables :
- `Matches` — clés étrangères vers `Leagues(Id)` et `Clubs(Id)` en `ON DELETE RESTRICT` ; contrainte `HomeClubId <> AwayClubId` ; index sur compétition+saison, clubs et date.
- `MatchTeamStats` — unique `(MatchId, Side)`, cascade sur le match.
- `MatchEvents` — unique `(MatchId, Sequence)`, index chronologique `(MatchId, Minute, AddedTime, Sequence)`, joueurs en `ON DELETE SET NULL`.
- `PlayerMatchRatings` — auteur `Users(Id)` RESTRICT, joueur CASCADE, **match RESTRICT** (un match évalué ne peut pas être supprimé : l'historique est protégé), notes contrôlées entre 0 et 10.

Colonnes ajoutées (ajouts uniquement, aucune donnée supprimée) :
- `MatchPerformances` : `MatchId` (nullable, FK `Matches` CASCADE), `TeamSide`, `IsStarter`, `Position`, `ShirtNumber`, `FormationX`, `FormationY`, `Shots`, `ShotsOnTarget`, `PassesCompleted`, `PassesAttempted`, `Interceptions`, `Tackles`, `DuelsWon`, `DuelsTotal`, `HasExpectedGoals`, `HasDistance`. Index unique partiel `(MatchId, PlayerId) WHERE MatchId IS NOT NULL`.
- `PitchEvents` : `Minute`, `IsSuccessful`, `ExpectedGoals`.

Aucune table d'un autre module n'est modifiée. `Leagues`, `Clubs`, `Players`, `Users` sont seulement référencées.

## Choix techniques
- **Objectif / subjectif séparés** : statistiques dans `MatchPerformances` / `MatchTeamStats`, évaluations dans `PlayerMatchRatings`, repositories distincts.
- **Évaluations immuables** : le repository n'expose ni `Update` ni `Delete` ; une révision crée une nouvelle ligne (`SupersedesRatingId`).
- **Chronologie** : ordre par `(Minute, AddedTime, Sequence)` ; la séquence est attribuée par SQLite dans l'instruction d'insertion.
- **xG / distance « non disponible »** : les colonnes historiques étant `NOT NULL DEFAULT 0`, deux indicateurs `HasExpectedGoals` / `HasDistance` évitent de confondre 0 mesuré et donnée absente. Les lignes existantes avec une valeur > 0 sont marquées disponibles par la migration.
- **Dates** stockées en UTC ISO 8601 pour que le tri SQLite soit chronologique.
- **Méthodes `internal static Insert(...)`** sur les repositories : elles serviront à l'import CSV/JSON en une seule transaction (F8).

## Points à coordonner avec l'équipe
1. **Numéro de migration 2** : si un autre membre prépare aussi une migration 2, il faut convenir de l'ordre avant fusion.
2. **`IMatchReferenceDataReader` / `SqliteMatchReferenceDataReader`** : lecture seule de `Leagues` et `Clubs` (noms, logos), car ces modules n'exposent pas encore de repository. C'est une exception provisoire à la règle « pas de SQL vers les tables des autres modules » : à remplacer par un adaptateur sur leurs repositories dès qu'ils existent (le contrat reste identique).
3. **Type de `MatchPerformance.ExpectedGoals` / `DistanceKm`** passé à `double?` : aucun autre code du dépôt ne les utilisait.
4. Les matchs exigent une ligue et deux clubs existants (FK) : leur création reste du ressort des modules championnats / clubs.

## Vérification
`dotnet run --project .\tests\Carreer_manager.RepositoryTests\Carreer_manager.RepositoryTests.csproj` → **107 réussis, 0 échec** (95 existants + 12 nouveaux, dont la migration 1 → 2 sur une base contenant une performance historique).

## Message de commit
```
feat(matchs): persistance du module Match & Performance (migration 2)

- Ajoute les modèles Match, MatchEvent, MatchTeamStats, PlayerMatchRating
  et les énumérations MatchStatus, TeamSide, MatchEventType, RatingMethod
- Ajoute la migration 2 : tables Matches, MatchTeamStats, MatchEvents,
  PlayerMatchRatings ; colonnes ajoutées à MatchPerformances et PitchEvents
  (aucune donnée existante supprimée)
- Rattache MatchPerformance à un match ; xG et distance nullables
- Ajoute 7 contrats de repository et leurs implémentations SQLite
  via DatabaseConnectionFactory
- Évaluations en ajout seul, match évalué non supprimable
- Lecture seule provisoire de Leagues/Clubs via IMatchReferenceDataReader
- Ajoute 12 tests de persistance
```
