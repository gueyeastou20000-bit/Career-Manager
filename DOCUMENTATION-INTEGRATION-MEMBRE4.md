# Career Manager — Livrables d'intégration du Membre 4 (Match & Performance Analysis)

Réponse à la demande « Livrables et intégration — Membre 4 » (préparation de l'intégration de Scout AI, membre 5).
Code de référence : `main @ 0f6189b` + étapes F1 à F8 (voir `livraison/`). Tout ce qui est décrit ici est **implémenté et testé** (148 tests réussis) ; ce qui ne l'est pas est signalé explicitement.

> ⚠️ La demande reçue s'arrête au milieu de la section 3 (« Les relations entre les ident… »). Les sections suivantes éventuelles ne sont pas traitées : merci de renvoyer la fin du message.

---

## Sommaire
1. [Images](#1-images)
2. [Données sportives prises en charge](#2-données-sportives-prises-en-charge)
3. [Paramètres et validations par opération](#3-paramètres-et-validations-par-opération)
4. [Points d'attention pour Scout AI](#4-points-dattention-pour-scout-ai)
5. [Annexe : valeurs des énumérations](#5-annexe--valeurs-des-énumérations)

---

## 1. Images

### 1.1 Schémas
| Fichier | Contenu |
|---|---|
| `schemas/schema-entites.png` | Tables SQLite du module, colonnes clés, clés étrangères et comportement à la suppression (CASCADE / RESTRICT / SET NULL), séparation objectif / subjectif |
| `schemas/schema-services.png` | Interfaces publiques, repositories, interfaces des autres modules utilisées (joueurs, ligues/clubs, authentification) |

### 1.2 Captures d'écran
Les captures sont réalisées sur une **copie de démonstration** de l'application, avec une **base de données isolée** remplie de données fictives (clubs, joueurs et matchs inventés), créées par les services du module (donc soumises aux mêmes validations). Deux réglages existent uniquement dans cette copie et **ne sont pas livrés** : le chemin de la base (variable d'environnement) et un évaluateur fictif « Analyste démo » permettant d'afficher le formulaire d'évaluation tant que l'authentification (membre 3) n'est pas branchée.

| Demandé | Fichier | Écran de l'application |
|---|---|---|
| Liste des matchs | `captures/01-liste-des-matchs.png` | Matchs |
| Détails d'un match | `captures/02-details-du-match.png` | Fiche match (en-tête) |
| Création et modification d'un match | `captures/03-creation-match.png`, `04-modification-match.png` | Bouton « Nouveau match » / « Modifier » |
| Gestion des équipes participantes | `captures/05-equipes-participantes.png` | Dans le formulaire de match : clubs domicile/extérieur, nom d'équipe, formations. **Il n'existe pas d'écran séparé** : clubs et équipes appartiennent à d'autres modules. |
| Chronologie des événements | `captures/06-chronologie.png` | Onglet « Chronologie » |
| Enregistrement des événements | `captures/07-ajout-evenement.png` | « Ajouter un événement » |
| Statistiques collectives | `captures/08-stats-collectives.png` | Onglet « Statistiques » (bloc collectif, bouton « Saisir ») |
| Statistiques individuelles | `captures/09-stats-individuelles.png` | Onglet « Statistiques » (tableau joueurs) |
| Fiche de performance d'un joueur | `captures/10-fiche-performance.png` | Formulaire de performance |
| Évaluations | `captures/11-evaluations.png`, `11b-historique-evaluations.png`, `12-formulaire-evaluation.png` | Onglet « Notes » : synthèse, historique (4 notes + collectif, auteur, date, note globale calculée ou saisie), formulaire |
| Terrain tactique | `captures/13-terrain-tactique.png` | Onglet « Terrain » |
| Historique des performances | `captures/14-historique.png`, `15-evolution.png`, `16-comparaison.png` | « Historique & Évolution » |
| Importation CSV | `captures/17-import-csv.png` | Bouton « Importer » |
| Importation JSON | `captures/18-import-json.png` | Bouton « Importer » |
| Résultats et erreurs d'importation | `captures/19-import-resultat.png`, `20-import-erreurs.png` | Fenêtre d'import après « Vérifier » / « Importer » |

> État : toutes les captures (01 à 20, plus 11b) sont réalisées, sur la base de démonstration. Les captures 17 à 20 utilisent les fichiers de `exemples-import/` :
> - 17 et 18 : contenu collé puis « Vérifier » ; aucune écriture.
> - 19 : « Importer » réellement exécuté sur la base de démonstration (2 matchs créés). La base réelle n'est pas concernée.
> - 20 : fichier avec erreurs puis « Vérifier » : 5 erreurs, rien n'est importé.
>
> Le terrain tactique (13) est affiché tel qu'il tient à l'écran ; le bas du terrain est coupé par la hauteur de la fenêtre.

---

## 2. Données sportives prises en charge

Conventions générales :
- **Identifiants** : `Guid` (stockés en `TEXT`, format `D`).
- **Dates** : `DateTimeOffset`, stockées en **UTC ISO 8601** (format « O »), affichées en heure locale.
- **Données indisponibles** : `null` (jamais 0 par défaut) pour xG, distance, scores, statistiques collectives facultatives.
- **Objectif / subjectif** : les statistiques (objectives) et les évaluations (subjectives) sont dans **des tables, des modèles et des services différents** ; une évaluation ne modifie jamais une statistique.

### 2.1 Matchs — table `Matches`, modèle `Models/Match.cs`

| Donnée | Propriété C# | Type | Obligatoire | Règle |
|---|---|---|---|---|
| Identifiant | `Id` | `Guid` | oui (généré) | non vide |
| Compétition | `CompetitionId` | `Guid` | oui | doit exister dans `Leagues` (FK RESTRICT) |
| Saison | `Season` | `string` | oui | `AAAA/AAAA` (années consécutives, ex. `2025/2026`) ou `AAAA` |
| Journée / tour | `Round` | `string` | non (`""`) | ≤ 200 caractères |
| Club domicile | `HomeClubId` | `Guid` | oui | existe dans `Clubs` (FK RESTRICT) |
| Club extérieur | `AwayClubId` | `Guid` | oui | existe dans `Clubs`, **différent** du club domicile (CHECK) |
| Équipe domicile / extérieure | `HomeTeamName` / `AwayTeamName` | `string` | non (`""`) | ex. « Équipe première », « U19 » ; ≤ 200 caractères |
| Date et heure | `KickoffAt` | `DateTimeOffset` | oui | non vide ; stockée en UTC |
| Stade | `Stadium` | `string` | non (`""`) | ≤ 200 caractères |
| Statut | `Status` | `MatchStatus` | oui (défaut `Scheduled`) | `Scheduled`, `Live`, `Finished`, `Postponed`, `Cancelled` ; transitions contrôlées (§3.1) |
| Score | `HomeScore` / `AwayScore` | `int?` | selon statut | **obligatoires** (les deux) si `Live` ou `Finished` ; **interdits** sinon ; ≥ 0 |
| Formations | `HomeFormation` / `AwayFormation` | `string` | non (`""`) | format `4-3-3`, `4-2-3-1`… (3 à 5 lignes, chiffres 1–9, total = 10 joueurs de champ) |
| Notes | `Notes` | `string` | non (`""`) | texte libre |
| Création / mise à jour | `CreatedAt` / `UpdatedAt` | `DateTimeOffset` | auto | UTC |

Données dérivées (non stockées, `MatchOverview`) : nom et logo de la compétition et des clubs, libellé d'équipe (« Club (U19) »), libellé du score et du statut.
Le **résultat** (V/N/D) est calculé à partir du score, du point de vue d'un joueur, dans l'historique (`PerformanceHistoryEntry.Result`, ex. `V 2-1`).

### 2.2 Événements — table `MatchEvents`, modèle `Models/MatchEvent.cs`

| Donnée | Propriété | Type | Obligatoire | Règle |
|---|---|---|---|---|
| Identifiant | `Id` | `Guid` | oui (généré) | |
| Match associé | `MatchId` | `Guid` | oui | FK `Matches`, **CASCADE** ; match `Live` ou `Finished` uniquement |
| Type | `Type` | `MatchEventType` | oui | 16 types (§5) |
| Équipe | `Side` | `TeamSide?` | selon type | interdit pour les événements de déroulement, obligatoire sinon |
| Joueur concerné | `PlayerId` | `Guid?` | selon type | obligatoire sauf déroulement et « grosse occasion » ; FK `Players` **SET NULL** |
| Joueur associé | `RelatedPlayerId` | `Guid?` | selon type | passeur (but, occasion) ou **entrant obligatoire** (remplacement) ; différent du joueur principal |
| Minute | `Minute` | `int` | oui | 0 à 120 |
| Temps additionnel | `AddedTime` | `int` | non (0) | 0 à 30, seulement aux minutes 45, 90, 105, 120 |
| Position chronologique | `Sequence` | `int` | auto | attribuée par la base, **unique par match** ; départage deux événements à la même minute |
| Position sur le terrain | `PitchX` / `PitchY` | `double?` | non | 0 à 100, les deux ou aucun |
| Description | `Description` | `string` | non (`""`) | ≤ 500 caractères |
| Création | `CreatedAt` | `DateTimeOffset` | auto | UTC |

Affichage de la minute : `DisplayMinute` → `45+2'`.
Règles d'association au match et de chronologie :
- un joueur ne peut pas agir pour l'équipe adverse de celle pour laquelle il a une performance dans ce match ;
- pas d'action d'un joueur **après son expulsion** (second jaune / rouge) ou **après sa sortie** (remplacement) ;
- un **second jaune** exige un premier jaune antérieur ; un deuxième « jaune simple » est refusé ;
- un joueur entrant ne peut entrer qu'une fois ;
- **but contre son camp** : `Side` et `PlayerId` = équipe et joueur fautifs ; le but est compté pour l'adversaire ;
- incohérence entre buts des événements et score officiel → **avertissement** (non bloquant).

Ne pas confondre avec les **actions spatiales** (`PitchEvents`, §2.4) : tirs, passes clés, etc. positionnés sur le terrain et rattachés à la performance d'un joueur.

### 2.3 Statistiques

#### a) Individuelles par match — table `MatchPerformances`, modèle `Models/MatchPerformance.cs`
Une ligne par **joueur et par match** (index unique `MatchId + PlayerId`).

| Donnée | Propriété | Type | Unité / règle |
|---|---|---|---|
| Joueur | `PlayerId` | `Guid` | FK `Players` CASCADE ; joueur lu via `IPlayerRepository` |
| Match | `MatchId` | `Guid?` | FK `Matches` CASCADE ; `null` = performance historique antérieure au module |
| Équipe | `TeamSide` | `TeamSide?` | obligatoire pour une performance de match |
| Date / adversaire | `MatchDate` / `Opponent` | `DateOnly` / `string` | **dérivés du match** (date locale du coup d'envoi, nom du club adverse) |
| Titulaire | `IsStarter` | `bool` | |
| Poste | `Position` | `string` | abréviation ≤ 10 caractères, mise en majuscules (GK, CB, CM, ST…) |
| Numéro | `ShirtNumber` | `int?` | 1 à 99 |
| Position dans la formation | `FormationX` / `FormationY` | `double?` | 0 à 100 ; null = placement automatique selon la formation |
| Minutes jouées | `MinutesPlayed` | `int` | 0 à 130 |
| Buts, passes décisives | `Goals`, `Assists` | `int` | ≥ 0 |
| Tirs / cadrés | `Shots`, `ShotsOnTarget` | `int` | ≥ 0 ; cadrés ≤ tirs |
| Passes réussies / tentées | `PassesCompleted`, `PassesAttempted` | `int` | réussies ≤ tentées |
| Passes progressives | `ProgressivePasses` | `int` | ≤ passes tentées |
| Interceptions, tacles | `Interceptions`, `Tackles` | `int` | ≥ 0 |
| Duels gagnés / disputés | `DuelsWon`, `DuelsTotal` | `int` | gagnés ≤ disputés |
| Expected goals | `ExpectedGoals` | `double?` | 0 à 10 ; **null = indisponible** |
| Distance | `DistanceKm` | `double?` | km, 0 à 20 ; **null = indisponible** |
| Précision des passes | `PassAccuracyPct` | calculé | % arrondi à 0,1 ; null si aucune passe |

Un joueur à 0 minute ne peut avoir aucune statistique.

#### b) Collectives par match — table `MatchTeamStats`, modèle `Models/MatchTeamStats.cs`
Une ligne par **match et par équipe** (`Side` 0 = domicile, 1 = extérieur ; unique).
Toutes les valeurs sont **facultatives** (`null` = non saisi) : `PossessionPct` (%, 0–100, les deux équipes doivent totaliser 100 ± 1), `Shots`, `ShotsOnTarget` (≤ tirs), `Corners`, `Fouls`, `PassesCompleted` (≤ tentées), `PassesAttempted`, `DuelsWon` (entiers ≥ 0). `UpdatedAt` (UTC).
Avertissement si les buts cumulés des joueurs dépassent le score.

#### c) Par période — calculées (`StatTotals`, `Per90Stats`) et agrégées (`PlayerSeasonStats`)
- **Période de référence** : un match, une saison (`Match.Season`), ou l'ensemble des matchs enregistrés.
- **Matchs pris en compte** : matchs **terminés** uniquement (+ performances historiques sans match).
- **Valeurs par 90 minutes** : `valeur × 90 / minutes`, arrondi à 0,01. xG et distance sont rapportés aux **seules minutes où la donnée existe**. Moins de **270 minutes** → valeurs signalées comme peu représentatives (`Per90Stats.IsReliable = false`).
- **Taux** : précision des passes et duels gagnés en % (arrondi 0,1).
- **`PlayerSeasonStats`** (table existante, une ligne par joueur + saison + **nom** de compétition) : recalculée à la demande par `IPerformanceHistoryService.RefreshSeasonStats` ; `PassCompletionRate` en **%** ; xG et distance à 0 si indisponibles (colonnes non nullables, schéma d'origine conservé).

#### d) Source et période de collecte
- **Source** : saisie manuelle dans les écrans du module, ou **import CSV/JSON** (§3.7). Aucun fournisseur de données externe n'est connecté.
- **Période** : rattachement au match (`KickoffAt`) et à la saison (`Season`).
- ⚠️ **Limite actuelle** : la **source** (saisie / import / fournisseur) et la **date de collecte** ne sont **pas enregistrées** pour les performances individuelles (seuls `MatchTeamStats.UpdatedAt` et `MatchEvents.CreatedAt` existent). Si Scout AI en a besoin, une colonne `Source` + `CollectedAt` peut être ajoutée par une migration n° 3 (à coordonner).

### 2.4 Actions spatiales (terrain tactique) — table `PitchEvents`
`MatchPerformanceId` (FK CASCADE), `Type` (`EventType` : tir, passe clé, passe progressive, dribble, récupération, tacle, interception), `StartX/StartY/EndX/EndY` (0–100, **repère de l'équipe** : 0 = son but, 100 = but adverse ; l'affichage met l'équipe extérieure en miroir), `Minute?` (0–130), `IsSuccessful?`, `ExpectedGoals?` (**tirs uniquement**, 0–1), `VideoTimestampSec` (≥ 0). Le joueur doit avoir joué (> 0 minute).

### 2.5 Évaluations (scouting, subjectif) — table `PlayerMatchRatings`

| Donnée | Propriété | Type | Règle |
|---|---|---|---|
| Identifiant | `Id` | `Guid` | |
| Match | `MatchId` | `Guid` | FK RESTRICT ; match **terminé** ; le joueur doit avoir une performance dans ce match |
| Joueur | `PlayerId` | `Guid` | FK CASCADE |
| Auteur | `AuthorId` | `Guid` | FK `Users` RESTRICT ; **fixé par le service** depuis l'utilisateur authentifié (jamais fourni par l'appelant) |
| Rôle de l'auteur | `AuthorRole` | `UserRole` | figé au moment de l'évaluation ; rôles autorisés : Scout, VideoAnalyst, Manager |
| Date | `EvaluatedAt` | `DateTimeOffset` | fixée par le service (UTC) |
| **Note technique** | `Technical` | `double` | **0 à 10 inclus**, par pas de 0,5 |
| **Note tactique** | `Tactical` | `double` | **0 à 10 inclus**, par pas de 0,5 |
| **Note physique** | `Physical` | `double` | **0 à 10 inclus**, par pas de 0,5 |
| **Note mentale** | `Mental` | `double` | **0 à 10 inclus**, par pas de 0,5 |
| Note collective | `Collective` | `double` | 0 à 10, pas de 0,5 (critère supplémentaire du brief initial) |
| Note globale | `Overall` | `double` | 0 à 10 ; **calculée** (moyenne pondérée 20 % × 5 critères, arrondie à 0,1) ou **saisie** (`OverallMethod = Manual`) |
| Méthode | `OverallMethod` | `RatingMethod` | `WeightedAverage` (défaut) ou `Manual` |
| Commentaire / observations | `Comment` / `Observations` | `string` | ≤ 2000 / ≤ 4000 caractères |
| Révision de | `SupersedesRatingId` | `Guid?` | évaluation remplacée |

- **Où** : table `PlayerMatchRatings`, **distincte** de `MatchPerformances` (contrainte CHECK 0–10 en base).
- **Historisation** : une évaluation n'est **jamais modifiée ni supprimée** (le repository n'expose que `Add`). Une correction = `Revise` → **nouvelle ligne** qui référence l'ancienne ; seule la dernière version est « actuelle ». Seul l'auteur peut réviser, et seulement la version la plus récente. Un match évalué ne peut plus être supprimé.
- **Récupération** : `IPlayerRatingService.GetPlayerHistory(playerId)` (toutes versions, avec `IsCurrent`), `GetMatchRatings(matchId)`, `GetMatchSummary(matchId)` (moyennes des versions actuelles par joueur) ; `IPerformanceHistoryService.GetHistory` (note moyenne par match, séparée des stats).
- **À ne pas confondre** avec la table `ScoutingReports` (module des rapports de scouting, autre membre) : notes entières, autre table, non utilisée par ce module.

---

## 3. Paramètres et validations par opération

Toutes les opérations sont exposées par des **interfaces publiques** (`Carreer_manager.Services.Matches`), instanciées dans `App.xaml.cs` (`App.MatchService`, etc.). En cas de données invalides, elles lèvent **`MatchValidationException`** (`Errors : IReadOnlyList<string>`, messages en français) ; un identifiant inexistant lève **`KeyNotFoundException`**. Aucune n'écrit partiellement.

### 3.1 `IMatchService`
| Opération | Obligatoire | Facultatif | Retour / règles |
|---|---|---|---|
| `Search(MatchSearchCriteria criteria)` | `criteria` | `CompetitionId : Guid?`, `Season : string?`, `ClubId : Guid?` (domicile ou extérieur), `TeamName : string?` (partiel), `From : DateTimeOffset?` (inclus), `To : DateTimeOffset?` (exclu), `Status : MatchStatus?` — vides = ignorés, combinés en ET | `IReadOnlyList<MatchOverview>` |
| `GetOverview(Guid matchId)` / `GetById(Guid matchId)` | `matchId` | | `MatchOverview?` / `Match?` (null si absent) |
| `GetCompetitions()` / `GetClubs()` / `GetSeasons()` | | | références en lecture seule |
| `Create(Match match)` | `CompetitionId`, `Season`, `HomeClubId`, `AwayClubId`, `KickoffAt` ; score si `Live`/`Finished` | autres champs (défauts `""`, `Status = Scheduled`) | règles §2.1 ; références existantes ; textes nettoyés |
| `Update(Match match)` | match existant + champs obligatoires | | mêmes règles ; changement de statut soumis aux transitions |
| `ChangeStatus(Guid matchId, MatchStatus status, int? homeScore = null, int? awayScore = null)` | `matchId`, `status` | scores (défaut : score actuel, sinon 0 pour `Live`/`Finished`) | transitions autorisées : Programmé → En cours / Terminé / Reporté / Annulé ; En cours → Terminé / Reporté / Annulé ; Reporté → Programmé / Annulé ; Terminé et Annulé = définitifs. Le score est effacé pour Programmé / Reporté / Annulé. |
| `Delete(Guid matchId)` | `matchId` | | refusé si le match a des évaluations ; supprime en cascade stats, événements, performances, actions |

### 3.2 `IMatchEventService`
| Opération | Paramètres | Règles |
|---|---|---|
| `GetTimeline(Guid matchId)` | | événements ordonnés (minute, temps additionnel, séquence) avec noms d'équipe et de joueurs |
| `GetSelectablePlayers(Guid matchId, TeamSide side)` | | joueurs du club + joueurs ayant une performance pour ce côté |
| `Record(MatchEvent e)` | obligatoires : `MatchId`, `Type`, `Minute` ; selon type : `Side`, `PlayerId`, `RelatedPlayerId` ; facultatifs : `AddedTime` (0), `PitchX/Y`, `Description` (`""`) | §2.2 ; `Sequence` et `CreatedAt` fixés par le service |
| `Update(MatchEvent e)` | événement existant | ne peut pas changer de match ; séquence conservée |
| `Delete(Guid eventId)` | | |
| `GetScoreFromEvents(Guid matchId)` | | `(int Home, int Away)` d'après les buts (CSC compté pour l'adversaire) |
| `GetConsistencyWarnings(Guid matchId)` | | écarts buts / score officiel |

### 3.3 `IMatchStatisticsService` (objectif)
| Opération | Paramètres | Règles |
|---|---|---|
| `GetTeamStatistics(Guid matchId)` | | `MatchTeamStatistics` (comparaison domicile/extérieur, pourcentages) |
| `SaveTeamStatistics(Guid matchId, MatchTeamStats? home, MatchTeamStats? away)` | null = ne pas modifier ce côté | match `Live`/`Finished` ; §2.3 b |
| `GetPlayerStatistics(Guid matchId)` | | titulaires puis remplaçants, par équipe |
| `GetPlayerPerformances(Guid playerId)` | | toutes les performances du joueur |
| `SavePlayerPerformance(MatchPerformance p)` | obligatoires : `MatchId`, `PlayerId`, `TeamSide` ; compteurs défaut 0 ; `ExpectedGoals`/`DistanceKm`/`ShirtNumber`/`FormationX/Y` null par défaut | création ou mise à jour (unicité joueur + match) ; match `Live`/`Finished` ; §2.3 a |
| `DeletePlayerPerformance(Guid performanceId)` | | supprime aussi ses actions terrain |
| `GetConsistencyWarnings(Guid matchId)` | | buts joueurs > score, etc. |

### 3.4 `IPlayerRatingService` (subjectif)
| Opération | Paramètres | Règles |
|---|---|---|
| `CurrentEvaluator` | | utilisateur authentifié (`MatchEvaluator(UserId, Role, DisplayName)`) ou null → toute écriture est refusée |
| `PreviewOverall(double technical, double tactical, double physical, double mental, double collective)` | | note globale calculée (aperçu) |
| `Rate(PlayerMatchRating draft)` | obligatoires : `MatchId`, `PlayerId`, 5 critères ; facultatifs : `OverallMethod` (défaut calculé), `Overall` (si `Manual`), `Comment`, `Observations` (`""`) | `Id`, `AuthorId`, `AuthorRole`, `EvaluatedAt` **ignorés et fixés par le service** ; §2.5 |
| `Revise(Guid previousRatingId, PlayerMatchRating draft)` | id de la version à remplacer + nouvelles valeurs | même auteur ; dernière version uniquement ; match et joueur repris de l'original |
| `GetMatchRatings(Guid matchId)` / `GetPlayerHistory(Guid playerId)` | | `PlayerRatingView` (évaluation, nom, `IsCurrent`) |
| `GetMatchSummary(Guid matchId)` | | moyennes des versions actuelles par joueur |

### 3.5 `IMatchAnalysisService` (terrain)
| Opération | Paramètres | Règles |
|---|---|---|
| `GetPitchData(Guid matchId)` | | joueurs positionnés, actions et événements localisés (repère d'affichage) |
| `RecordAction(PitchEvent a)` | obligatoires : `MatchPerformanceId`, `Type`, `StartX/Y`, `EndX/Y` ; facultatifs : `Minute`, `IsSuccessful`, `ExpectedGoals`, `VideoTimestampSec` (0) | §2.4 |
| `DeleteAction(Guid actionId)` | | |
| `SetFormationPosition(Guid performanceId, double x, double y)` | | 0 à 100 |

### 3.6 `IPerformanceHistoryService` (historique, comparaison)
| Opération | Paramètres | Retour |
|---|---|---|
| `GetPlayers(string? search = null)` | | joueurs (via `IPlayerRepository`) |
| `GetPlayerSeasons(Guid playerId)` | | saisons, plus récente d'abord |
| `GetHistory(Guid playerId, string? season = null)` | season null = toutes | entrées match par match (stats **et** note moyenne séparées), totaux, note moyenne (chaque match évalué pèse 1) |
| `GetSeasonSummaries(Guid playerId)` | | une synthèse par saison |
| `GetSeries(Guid playerId, PerformanceMetric metric, string? season = null)` | `metric` : note, minutes, buts, PD, tirs, xG, précision passes, duels, actions défensives, distance | points (valeur null = indisponible), moyenne mobile 3 matchs |
| `Compare(IEnumerable<Guid> playerIds, string? season = null)` | ids inconnus ignorés | `PlayerComparisonRow` : totaux, `Per90Stats`, note moyenne — **format prévu pour Scout AI / comparateur** |
| `RefreshSeasonStats(Guid playerId)` | | recalcule `PlayerSeasonStats` (idempotent) |

### 3.7 `IMatchImportService` (CSV / JSON)
| Opération | Paramètres | Règles |
|---|---|---|
| `Validate(string content, MatchImportFormat format)` | `Json` ou `Csv` ; ≤ 5 000 000 caractères | **aucune écriture** ; rapport : erreurs localisées (« Ligne 4 », « Match 2 · performance 3 »), avertissements, volumes |
| `Import(string content, MatchImportFormat format)` | idem | valide puis écrit **en une transaction** (tout ou rien) ; `Imported = true` si écrit |
| `JsonTemplate` / `GetCsvTemplate(CsvImportKind kind)` | `Matches`, `Performances`, `Events` | modèles prêts à remplir |

Deux niveaux de contrôle : (1) **lecture** — une valeur illisible (ex. « abc » dans une colonne numérique, JSON mal formé) arrête l'analyse et seules ces erreurs sont listées ; (2) **cohérence** — si la lecture réussit, toutes les règles métier sont vérifiées et **toutes** les anomalies sont listées.

Exemples vérifiés avec le service sur la base de démonstration : `import-match-complet.json` (valide : 1 match, 2 fiches collectives, 4 performances, 7 événements), `import-matchs.csv` (valide : 2 matchs programmés), `import-performances-avec-erreurs.csv` (5 erreurs : doublons, joueur inconnu, minutes hors limites, tirs cadrés > tirs).

Formats, références (identifiant ou nom exact), dates (`2025-09-14T15:00:00+02:00` ou `jj/mm/aaaa hh:mm`), décimales (point ou virgule), doublons refusés : voir `livraison/F8-import-csv-json.md`. Exemples : `exemples-import/`.

### 3.8 Relations entre identifiants
```
Leagues.Id ──< Matches.CompetitionId
Clubs.Id   ──< Matches.HomeClubId / AwayClubId   (différents)
Matches.Id ──< MatchTeamStats.MatchId (≤ 1 par côté)
           ──< MatchEvents.MatchId
           ──< MatchPerformances.MatchId (≤ 1 par joueur)
           ──< PlayerMatchRatings.MatchId
Players.Id ──< MatchPerformances.PlayerId, MatchEvents.PlayerId / RelatedPlayerId,
               PlayerMatchRatings.PlayerId, PlayerSeasonStats.PlayerId
MatchPerformances.Id ──< PitchEvents.MatchPerformanceId
Users.Id   ──< PlayerMatchRatings.AuthorId
PlayerMatchRatings.Id ──< PlayerMatchRatings.SupersedesRatingId (révision)
```
Contraintes applicatives supplémentaires : une évaluation exige une performance du joueur dans le match ; un événement exige que le joueur n'ait pas joué pour l'autre équipe ; une action terrain exige une performance avec du temps de jeu.

---

## 4. Points d'attention pour Scout AI

1. **Quatre notes 0–10 demandées / cinq critères implémentés.** Technique, tactique, physique et mentale sont disponibles séparément, sur 0–10 inclus. Le module ajoute « collectif » et une note globale. ⚠️ **Le pas de 0,5 est imposé** (7,3 est refusé). Si Scout AI produit des notes continues, il faut soit arrondir au 0,5, soit valider ensemble la suppression de ce pas (modification d'une ligne dans `RatingCalculator`, sans migration).
2. **Scout AI ne doit pas écrire d'évaluation à la place d'un humain** : `Rate` fixe l'auteur depuis l'utilisateur authentifié et n'accepte que Scout, VideoAnalyst et Manager. Une note produite par l'IA devrait être stockée à part (à définir ensemble) pour rester distinguable.
3. **Lecture recommandée** : passer par les interfaces (`IPerformanceHistoryService.Compare/GetHistory`, `IPlayerRatingService.GetPlayerHistory`, `IMatchStatisticsService`) plutôt que par SQL direct, conformément aux règles d'intégration.
4. **Données indisponibles = null**, à ne pas interpréter comme 0 (xG, distance, statistiques collectives).
5. **Valeurs /90 sous 270 minutes** : à pondérer ou ignorer (`Per90Stats.IsReliable`).
6. **Source et date de collecte** non tracées pour les performances (§2.3 d).
7. Points ouverts déjà annoncés : numéro de migration 2, lecteur provisoire Leagues/Clubs, branchement de l'authentification (voir `livraison/NOTE_EQUIPE.md`).

---

## 5. Annexe : valeurs des énumérations

| Énumération | Valeurs (entier stocké) |
|---|---|
| `MatchStatus` | 0 Scheduled (Programmé) · 1 Live (En cours) · 2 Finished (Terminé) · 3 Postponed (Reporté) · 4 Cancelled (Annulé) |
| `TeamSide` | 0 Home (Domicile) · 1 Away (Extérieur) |
| `MatchEventType` | 0 KickOff · 1 HalfTime · 2 SecondHalfStart · 3 FullTime · 4 Goal · 5 OwnGoal · 6 PenaltyGoal · 7 PenaltyMissed · 8 YellowCard · 9 SecondYellowCard · 10 RedCard · 11 Substitution · 12 BigChance · 13 Injury · 14 ExtraTimeStart · 15 PenaltyShootoutStart |
| Événements de déroulement (sans équipe ni joueur) | KickOff, HalfTime, SecondHalfStart, FullTime, ExtraTimeStart, PenaltyShootoutStart |
| `EventType` (actions terrain) | 0 Shot · 1 KeyPass · 2 ProgressivePass · 3 Dribble · 4 BallRecovery · 5 Tackle · 6 Interception |
| `RatingMethod` | 0 WeightedAverage · 1 Manual |
| `PerformanceMetric` | 0 Rating · 1 Minutes · 2 Goals · 3 Assists · 4 Shots · 5 ExpectedGoals · 6 PassAccuracy · 7 DuelSuccess · 8 DefensiveActions · 9 DistanceKm |
| `UserRole` (autre module) autorisés à évaluer | 0 Scout · 1 VideoAnalyst · 2 Manager |
