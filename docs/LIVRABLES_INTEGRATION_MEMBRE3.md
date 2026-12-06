# CAREER MANAGER — DOSSIER DE LIVRABLES ET D'INTÉGRATION — MEMBRE 3

**Périmètre :** Comptes, Authentification, Sessions, Clubs, Ligues/Compétitions, Données fictives et Contrat d'identité de confiance (intégration Membre 5 IA).  
**Branche :** `feature/auth-and-fake-competitions`  
**Framework / Stack :** .NET 10 (`net10.0-windows10.0.26100.0`), WinUI 3, SQLite (`Microsoft.Data.Sqlite` 11.0.0), `BCrypt.Net-Next` 4.2.0 (WorkFactor 12), xUnit 2.9.3.

---

## 1. IMAGES ET CAPTURES D'ÉCRAN RÉELLES

Toutes les captures ci-dessous ont été générées à partir de l'application WinUI 3 compilée et exécutée (`docs/screenshots/`):

| # | Écran / État capturé | Fichier |
|---|---|---|
| 0 | Organisation du module Membre 3 et dépendances inter-modules | [00_architecture_dependances_membre3.png](./screenshots/00_architecture_dependances_membre3.png) |
| 1 | Écran de connexion (avec panneau comptes de démonstration) | [01_login.png](./screenshots/01_login.png) |
| 2 | Erreur de connexion (`ACCOUNT_PENDING`) | [02_login_error_pending.png](./screenshots/02_login_error_pending.png) |
| 3 | Création de compte (formulaire complet) | [03_register.png](./screenshots/03_register.png) |
| 4 | Erreur de validation à l'inscription (`INVALID_FULL_NAME` / champs invalides) | [04_register_validation_error.png](./screenshots/04_register_validation_error.png) |
| 5 | Tableau de bord authentifié (`HomePage` + périmètre IA vérifié) | [05_home_dashboard.png](./screenshots/05_home_dashboard.png) |
| 6 | Consultation et édition du profil utilisateur + mot de passe | [06_profile.png](./screenshots/06_profile.png) |
| 7 | Gestion des sessions (session courante, renouvellement, historique, révocation) | [07_sessions.png](./screenshots/07_sessions.png) |
| 8 | Consultation des clubs + formulaire création/modification | [08_clubs.png](./screenshots/08_clubs.png) |
| 9 | État liste vide lors d'une recherche sans correspondance (`ClubsPage`) | [09_clubs_empty_state.png](./screenshots/09_clubs_empty_state.png) |
| 10 | État de chargement (`ProgressRing`) | [10_loading_state.png](./screenshots/10_loading_state.png) |
| 11 | Consultation des compétitions + formulaire + clubs inscrits | [11_competitions.png](./screenshots/11_competitions.png) |
| 12 | Consultation des ligues + formulaire création/modification | [12_leagues.png](./screenshots/12_leagues.png) |
| 13 | Administration des comptes, statuts, rôles et rattachements clubs | [13_users_admin.png](./screenshots/13_users_admin.png) |

---

## 2. CONNEXIONS TECHNIQUES ATTENDUES

### 2.1 Point d'accès DI et interfaces publiques (`Carreer_manager.Contracts`)

Tous les services sont enregistrés en **singleton** dans `App.Services` (`AppServiceCollection` dans `Carreer_manager/App.xaml.cs`).  
Les autres modules ne doivent **jamais** instancier les repositories SQLite ni lire `Users` directement ; ils passent exclusivement par les interfaces de `Carreer_manager.Contracts` :

1. **`ISessionService`** (`Contracts/ISessionService.cs`) : état courant de session (`CurrentUser`, `CurrentRole`, `CurrentSession`, `IsAuthenticated`, `SessionLifetime`, `SessionChanged`).
2. **`IIdentityAccessService`** (`Contracts/IIdentityAccessService.cs`) : **service de confiance recommandé pour Membre 5 (IA) et les contrôles d'autorisation** — revalide la session en base et recharge l'utilisateur réel, son rôle, son statut, ses clubs, ses ligues, ses compétitions et ses permissions.
3. **`IAuthService`** (`Contracts/IAuthService.cs`) : `LoginAsync`, `RegisterAsync`, `ChangePasswordAsync`, `LogoutAsync`.
4. **`IAccountService`** (`Contracts/IAccountService.cs`) : consultation/édition de profil, activation/suspension de comptes, attribution de rôles, rattachements multi-clubs.
5. **`IClubService`** (`Contracts/IClubService.cs`) : consultation, recherche, création, modification, suppression de clubs.
6. **`ILeagueCompetitionService`** (`Contracts/ILeagueCompetitionService.cs`) : consultation, création, modification, suppression de ligues et compétitions, gestion des participations clubs ↔ compétitions.

### 2.2 Récupération des informations clés de l'utilisateur connecté

| Information demandée | Propriété / Méthode recommandée | Type C# |
|---|---|---|
| Identifiant utilisateur connecté | `IdentityAccessContext.UserId` (ou `ISessionService.CurrentUser?.Id`) | `Guid?` |
| État d'authentification | `IdentityAccessContext.IsAuthenticated` / `IdentityAccessContext.CanAccess` (ou `ISessionService.IsAuthenticated`) | `bool` |
| État d'activation du compte | `IdentityAccessContext.AccountStatus` + `IdentityAccessContext.IsAccountActive` (`UserDto.Status` / `UserDto.IsActive`) | `AccountStatus?` / `bool` |
| Rôle réel (rechargé depuis la DB) | `IdentityAccessContext.Role` (ou `ISessionService.CurrentRole`) | `UserRole?` |
| Club ou périmètre organisationnel | `IdentityAccessContext.OrganizationId` + `IdentityAccessContext.HasGlobalScope` | `Guid?` / `bool` |
| Clubs rattachés | `IdentityAccessContext.AttachedClubIds` ou `IAccountService.GetUserClubsAsync(userId)` | `IReadOnlyList<Guid>` / `IReadOnlyList<ClubDto>` |
| Ligues & Compétitions accessibles | `IdentityAccessContext.AccessibleLeagueIds` & `IdentityAccessContext.AccessibleCompetitionIds` (ou `ILeagueCompetitionService.GetCompetitionsForClubAsync(clubId)`) | `IReadOnlyList<Guid>` / `IReadOnlyList<CompetitionDto>` |
| Informations de permissions | `IdentityAccessContext.Permissions`, `CanAccessClubAsync(clubId)`, `CanAccessLeagueAsync(leagueId)`, `CanAccessCompetitionAsync(competitionId)`, `HasPermissionAsync(permission)` | `IReadOnlyList<string>` / `Task<bool>` |

### 2.3 Relations réelles entre `User`, `UserRole`, `Club`, `League` et `Competition`

Implémentation exacte dans les modèles (`Carreer_manager/Models/`) et le schéma SQLite (`DatabaseInitializer.cs`) avec `PRAGMA foreign_keys = ON` :

- **`User` ↔ `UserRole`** : propriété scalaire `User.Role` (`INTEGER` stocké en base, enum `UserRole`: `Player=0`, `Scout=1`, `Manager=2`, `Analyst=3`, `VideoAnalyst=4`, `DataModerator=5`, `Admin=6`, `SystemAdmin=7`).
- **`User` → `Club` (organisation principale)** : `User.OrganizationId` (`Guid?`, FK `Clubs(Id) ON DELETE SET NULL`).
- **`User` ↔ `Club` (rattachement multiple)** : table de jonction `UserClubs(UserId, ClubId, IsPrimary, AssignedAt)` modélisée par `UserClubMembership`.
- **`User` → `Player` (optionnel)** : `User.LinkedPlayerId` (`Guid?`) lie un compte `Player` à sa fiche joueur (`Players.Id`).
- **`User` 1 — 0..* `UserSession`** : `UserSessions(Id, UserId, SessionToken, CreatedAt, ExpiresAt, LastActivityAt, RevokedAt, DeviceName)` avec `ON DELETE CASCADE`.
- **`League` 1 — 0..* `Club`** : `Club.LeagueId` (`Guid?`, FK `Leagues(Id) ON DELETE SET NULL`).
- **`League` 1 — 0..* `Competition`** : `Competition.LeagueId` (`Guid?`, FK `Leagues(Id) ON DELETE SET NULL`). Nullable pour les compétitions transverses/continentales (ex. UEFA Champions League, Tournoi U21).
- **`Competition` * — * `Club`** : table de jonction `CompetitionClubs(CompetitionId, ClubId)` modélisée par `CompetitionClub`, complétée dans `CompetitionRepository.GetForClubAsync` par les compétitions liées à la `LeagueId` du club (`cc.ClubId = $clubId OR (cp.LeagueId IS NOT NULL AND c.LeagueId = cp.LeagueId)`).

---

## 3. PARAMÈTRES DOCUMENTÉS ET RÈGLES DE VALIDATION

### 3.1 Authentification (`IAuthService` / `AuthService`)

#### `LoginAsync(string email, string password, CancellationToken ct = default)`
| Paramètre | Type C# | Obligatoire | Défaut | Limites & validation | Comportement si absent / invalide |
|---|---|---|---|---|---|
| `email` | `string` | Oui | — | Non vide après `.Trim()`, format regex `^[^@\s]+@[^@\s]+\.[^@\s]+$` | Vide → `AuthResult.Fail("EMPTY_FIELDS", ...)` ; Format invalide → `AuthResult.Fail("INVALID_EMAIL", ...)` ; Inconnu → `"INVALID_CREDENTIALS"` |
| `password` | `string` | Oui | — | Non vide, vérifié par `BCrypt.Net.BCrypt.Verify` (WorkFactor 12) | Vide → `"EMPTY_FIELDS"` ; Incorrect → `"INVALID_CREDENTIALS"` |
| `ct` | `CancellationToken` | Non | `default` | Jeton d'annulation async | Propage `OperationCanceledException` |

**Règles d'état de compte à la connexion :**
- `AccountStatus.Suspended` → `AuthResult.Fail("ACCOUNT_SUSPENDED", ...)`
- `AccountStatus.PendingValidation` → `AuthResult.Fail("ACCOUNT_PENDING", ...)`
- `AccountStatus.Active` → Met à jour `LastLoginAt`, démarre une session persistée (`8h`), retourne `AuthResult.Ok(UserDto, SessionDto)`.

#### `RegisterAsync(RegisterRequest request, CancellationToken ct = default)`
| Paramètre / Champ | Type C# | Obligatoire | Défaut | Limites & validation | Comportement si absent / invalide |
|---|---|---|---|---|---|
| `request` | `RegisterRequest` | Oui | — | Non null | Si null ou champ texte requis vide → `"EMPTY_FIELDS"` |
| `request.Email` | `string` | Oui | — | Trim + lowercase, max 254 car., regex email valide, unique (`COLLATE NOCASE`) | Format invalide → `"INVALID_EMAIL"` ; Doublon → `"EMAIL_EXISTS"` |
| `request.Password` | `string` | Oui | — | 8 à 128 car., >= 1 majuscule, >= 1 minuscule, >= 1 chiffre | Non conforme → `"PASSWORD_WEAK"` |
| `request.ConfirmPassword` | `string` | Oui | — | Égal à `Password` | Différent → `"PASSWORD_MISMATCH"` |
| `request.FullName` | `string` | Oui | — | Trim, longueur 2 à 100 car. | Vide → `"EMPTY_FIELDS"` ; < 2 ou > 100 → `"INVALID_FULL_NAME"` |
| `request.RequestedRole` | `UserRole` | Non | `UserRole.Player` | Autorisés : `Player`, `Scout`, `Manager`, `Analyst`, `VideoAnalyst` | Rôle privilégié (`Admin`, `SystemAdmin`, `DataModerator`) → `"ROLE_NOT_ALLOWED"` |
| `request.OrganizationId` | `Guid?` | Non | `null` | Doit exister dans `Clubs` si fourni | Club inexistant → `"INVALID_ORGANIZATION"` |

**Effet :** Crée l'utilisateur avec `Status = AccountStatus.PendingValidation` et **ne démarre pas de session** tant qu'un administrateur n'a pas activé le compte.

#### `ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, string confirmNewPassword, CancellationToken ct = default)`
| Paramètre | Type C# | Obligatoire | Défaut | Limites & validation | Comportement si absent / invalide |
|---|---|---|---|---|---|
| `userId` | `Guid` | Oui | — | Utilisateur existant en base | Inexistant → `"USER_NOT_FOUND"` |
| `currentPassword` | `string` | Oui | — | Non vide, correspond au `PasswordHash` actuel | Vide → `"EMPTY_FIELDS"` ; Faux → `"INVALID_CREDENTIALS"` |
| `newPassword` | `string` | Oui | — | 8..128 car., 1 maj, 1 min, 1 chiffre | Faible → `"PASSWORD_WEAK"` |
| `confirmNewPassword` | `string` | Oui | — | Égal à `newPassword` | Différent → `"PASSWORD_MISMATCH"` |

### 3.2 Sessions (`ISessionService` / `SessionService`)

- **Durée de vie par défaut (`SessionLifetime`) :** `TimeSpan.FromHours(8)` (8 heures, configurable en constructeur pour tests).
- **Expiration :** Calculée via `ExpiresAt = CreatedAt + SessionLifetime`. `UserSession.IsExpired()` vérifie `DateTimeOffset.UtcNow >= ExpiresAt`.
- **Renouvellement (`RenewSessionAsync`) :** Refuse si aucune session active, si expirée ou si révoquée en base (`RevokedAt != null`). Sinon prolonge `ExpiresAt = UtcNow + SessionLifetime`, met à jour `LastActivityAt`, persiste en base et déclenche `SessionChanged`.
- **Validation (`ValidateCurrentSessionAsync`) :** Vérifie en mémoire et dans `UserSessions` + `Users` que la session n'est ni expirée ni révoquée, et que le compte utilisateur est toujours `AccountStatus.Active`. En cas d'échec, détruit la session active.
- **Révocation (`RevokeSessionAsync(Guid sessionId)` / `EndSessionAsync`) :** Renseigne `RevokedAt = UtcNow` en SQLite et déconnecte la session courante si c'est elle.

| Méthode | Paramètre | Type C# | Obligatoire | Défaut | Comportement si invalide |
|---|---|---|---|---|---|
| `StartSessionAsync` | `user` | `UserDto` | Oui | — | `ArgumentNullException` si null |
| `StartSessionAsync` | `deviceName` | `string?` | Non | `Environment.MachineName` | Fallback sur `Environment.MachineName` |
| `GetUserSessionsAsync` | `userId` | `Guid` | Oui | — | Retourne liste vide si aucune session |
| `RevokeSessionAsync` | `sessionId` | `Guid` | Oui | — | Retourne `false` si introuvable ou déjà révoquée |

### 3.3 Gestion des comptes & attribution des rôles (`IAccountService` / `AccountService`)

| Méthode | Paramètre | Type C# | Obligatoire | Défaut | Limites & règles | Comportement si invalide |
|---|---|---|---|---|---|---|
| `UpdateProfileAsync` | `userId` | `Guid` | Oui | — | Compte existant | `"USER_NOT_FOUND"` |
| `UpdateProfileAsync` | `fullName` | `string` | Oui | — | Trim, 2..100 car. | `"INVALID_FULL_NAME"` |
| `UpdateProfileAsync` | `photoPath` | `string?` | Non | `null` | Trim ou null si vide | Stocké `null` si vide |
| `UpdateAccountStatusAsync` | `targetUserId`, `newStatus` | `Guid`, `AccountStatus` | Oui | — | Interdit de suspendre/désactiver le dernier `SystemAdmin` actif ; révoque les sessions si statut != `Active` | `"USER_NOT_FOUND"` ou `"LAST_SYSTEM_ADMIN"` |
| `AssignRoleAsync` | `targetUserId`, `newRole` | `Guid`, `UserRole` | Oui | — | Interdit de rétrograder le dernier `SystemAdmin` actif | `"USER_NOT_FOUND"` ou `"LAST_SYSTEM_ADMIN"` |
| `SetPrimaryOrganizationAsync` | `targetUserId`, `clubId` | `Guid`, `Guid?` | Oui / Non | — / — | `clubId` doit exister dans `Clubs` si non null | `"USER_NOT_FOUND"` ou `"CLUB_NOT_FOUND"` |
| `AssignClubMembershipAsync` | `targetUserId`, `clubId`, `isPrimary` | `Guid`, `Guid`, `bool` | Oui / Oui / Non | `false` | Utilisateur et club existants | `"USER_NOT_FOUND"` ou `"CLUB_NOT_FOUND"` |

### 3.4 Clubs, Ligues & Compétitions (`IClubService` & `ILeagueCompetitionService`)

- **`SaveClubRequest` (`CreateAsync` / `UpdateAsync`) :** `Name` (`string`, oblig., 2..100 car.), `Country` (`string`, oblig.), `City` (`string`, oblig.), `LeagueId` (`Guid?`, opt., défaut `null`, vérifié en base si fourni → `"LEAGUE_NOT_FOUND"`), `LogoPath` (`string?`, opt., défaut `null`).
- **`SaveLeagueRequest` (`CreateLeagueAsync` / `UpdateLeagueAsync`) :** `Name` (`string`, oblig.), `Country` (`string`, oblig.), `Tier` (`int`, oblig., défaut `1`, bornes `1..10` → `"INVALID_TIER"`), `LogoPath` (`string?`, opt., défaut `null`).
- **`SaveCompetitionRequest` (`CreateCompetitionAsync` / `UpdateCompetitionAsync`) :** `Name` (`string`, oblig.), `Season` (`string`, oblig.), `Type` (`CompetitionType`, oblig.), `Country` (`string`, oblig.), `LeagueId` (`Guid?`, opt., défaut `null`), `StartDate` (`DateOnly?`, opt., défaut `null`), `EndDate` (`DateOnly?`, opt., défaut `null`, règle `EndDate >= StartDate` → `"INVALID_DATES"`), `IsActive` (`bool`, opt., défaut `true`), `LogoPath` (`string?`, opt., défaut `null`).
- **`AssignClubToCompetitionAsync(Guid competitionId, Guid clubId)` :** Vérifie l'existence de la compétition (`"COMPETITION_NOT_FOUND"`) et du club (`"CLUB_NOT_FOUND"`).

### 3.5 Contrôles d'accès associés

- **Portée globale (`HasGlobalScope = true`) :** `Admin`, `SystemAdmin`, `DataModerator` — accès à tous les clubs, ligues et compétitions.
- **Portée restreinte par rattachement (`HasGlobalScope = false`) :** `Player`, `Scout`, `Manager`, `Analyst`, `VideoAnalyst` — accès uniquement aux clubs présents dans `OrganizationId` + `UserClubs`, aux ligues associées à ces clubs, et aux compétitions liées à ces clubs/ligues (fail-closed : si aucun club rattaché, la liste accessible est vide).
- **Administration (`UsersRoles`, écriture Clubs/Ligues/Compétitions dans l'UI) :** réservée à `Admin`, `SystemAdmin`, `DataModerator`.

---

## 4. CONNEXION AVEC LE MEMBRE 5 — INTELLIGENCE ARTIFICIELLE (PRIORITAIRE)

### Principe de sécurité
Les assistants IA du Membre 5 (`ClientScoutAssistant`, `BackOfficeAdminAssistant` via `IAssistantService`) **ne doivent jamais** accéder directement à SQLite ni se fier à un `UserRole` saisi ou forgé par l'interface graphique.

1. **Service fournissant l'identité de confiance :** `IIdentityAccessService` (implémenté par `IdentityAccessService`, s'appuyant sur `ISessionService`, `SessionRepository`, `UserRepository`, `ClubRepository`, `LeagueRepository`, `CompetitionRepository`).
2. **Identification de l'utilisateur connecté :** `GetCurrentContextAsync()` lit l'identifiant de session active dans `ISessionService.CurrentSession`, vérifie en base `UserSessions` que la session existe, n'est pas révoquée et n'est pas expirée, puis recharge l'enregistrement `User` depuis `UserRepository`.
3. **Détermination du rôle réel :** Lu exclusivement depuis la colonne `Users.Role` rechargée en base (jamais depuis un paramètre UI).
4. **Récupération du club et de l'organisation :** Via `IdentityAccessContext.OrganizationId` (club principal) et `IdentityAccessContext.AttachedClubIds` (table `UserClubs` + `OrganizationId`), ou `IAccountService.GetUserClubsAsync(userId)` pour les détails `ClubDto`.
5. **Vérification d'accès à une compétition :** Via `IIdentityAccessService.CanAccessCompetitionAsync(competitionId)` (ou `ctx.CanAccessCompetition(competitionId)`), qui vérifie `ctx.CanAccess && (ctx.HasGlobalScope || ctx.AccessibleCompetitionIds.Contains(competitionId))`.
6. **Génération du contexte pour `IAssistantService` :** `await _identityAccess.TryCreateVerifiedAssistantContextAsync(ct)` retourne un `AssistantContext` certifié (ou `null` si non autorisé).
7. **Distinction identité absente, inactive ou non authentifiée :**
   `IdentityAccessContext.StatusCode` (`IdentityStatusCode`) distingue explicitement :
   - `IdentityStatusCode.Unauthenticated` : aucune session active.
   - `IdentityStatusCode.SessionExpired` : session dépassant `ExpiresAt` (déconnexion automatique).
   - `IdentityStatusCode.SessionRevoked` : session fermée/révoquée en base (déconnexion automatique).
   - `IdentityStatusCode.AccountNotFound` : compte supprimé de la base.
   - `IdentityStatusCode.AccountPendingValidation` : compte existant mais non validé (`AccountStatus.PendingValidation`).
   - `IdentityStatusCode.AccountSuspended` : compte suspendu (`AccountStatus.Suspended`).
   - `IdentityStatusCode.Authenticated` : identité valide et active (`CanAccess == true`).
8. **Erreurs retournables :** `GetCurrentContextAsync` ne lève pas d'exception métier sur état invalide ; il retourne un `IdentityAccessContext` avec `CanAccess = false`, `StatusCode != Authenticated` et `StatusMessage` explicite (ou `null` pour `TryCreateVerifiedAssistantContextAsync`).

---

## 5. LIVRABLES TECHNIQUES

### 5.1 Fichiers source du module Membre 3

- **Contrats & DTOs (`Carreer_manager/Contracts/`) :**
  `IAuthService.cs`, `ISessionService.cs`, `IIdentityAccessService.cs`, `IAccountService.cs`, `IClubService.cs`, `ILeagueCompetitionService.cs`, `DTOs/AuthResult.cs`, `DTOs/RegisterRequest.cs`, `DTOs/UserDto.cs`, `DTOs/SessionDto.cs`, `DTOs/IdentityAccessContext.cs`, `DTOs/OperationResult.cs`, `DTOs/ClubDto.cs`, `DTOs/LeagueDto.cs`, `DTOs/CompetitionDto.cs`.
- **Sécurité, Auth & Sessions (`Carreer_manager/Auth/`) :**
  `AuthService.cs`, `SessionService.cs`, `IdentityAccessService.cs`, `Security/IPasswordHasher.cs`, `Security/BcryptPasswordHasher.cs`.
- **Services métier & DI (`Carreer_manager/Services/`) :**
  `AccountService.cs`, `ClubService.cs`, `LeagueCompetitionService.cs`, `DI/AppServiceCollection.cs`, `Navigation/NavigationCatalog.cs`, `Navigation/NavigationService.cs`.
- **Modèles & Enums (`Carreer_manager/Models/`, `Carreer_manager/Domain/Enums/`) :**
  `User.cs`, `UserSession.cs`, `UserClubMembership.cs`, `Club.cs`, `League.cs`, `Competition.cs`, `CompetitionClub.cs`, `AccountStatus.cs`, `UserRole.cs`, `CompetitionType.cs`.
- **Accès Données & Seed (`Carreer_manager/Data/`) :**
  `DbConnectionFactory.cs`, `DatabaseInitializer.cs`, `MockDataSeeder.cs`, `UserRepository.cs`, `SessionRepository.cs`, `ClubRepository.cs`, `LeagueRepository.cs`, `CompetitionRepository.cs`.
- **Interfaces WinUI 3 (`Carreer_manager/`) :**
  `App.xaml.cs`, `MainWindow.xaml` / `.cs`, `Pages/HomePage.xaml` / `.cs`, `Pages/ProfilePage.xaml` / `.cs`, `Pages/SessionsPage.xaml` / `.cs`, `Pages/ClubsPage.xaml` / `.cs`, `Pages/CompetitionsPage.xaml` / `.cs`, `Pages/UsersAdminPage.xaml` / `.cs`.
- **Tests (`Carreer_manager.Tests/`) :**
  `Carreer_manager.Tests.csproj`, `TestEnvironment.cs`, `AuthServiceTests.cs`, `SessionServiceTests.cs`, `IdentityAccessServiceTests.cs`, `AccountClubLeagueCompetitionTests.cs`.

### 5.2 Exemples d'utilisation pour les autres modules et le Membre 5 (IA)

```csharp
// Exemple 1 : Vérification d'identité et autorisation dans le Membre 5 (IA)
var identityAccess = App.Services.GetRequiredService<IIdentityAccessService>();
var accessContext = await identityAccess.GetCurrentContextAsync(ct);

if (!accessContext.CanAccess)
{
    // Distingue Unauthenticated, SessionExpired, SessionRevoked, AccountPendingValidation, AccountSuspended
    return new AssistantResponse(
        Summary: $"Accès refusé ({accessContext.StatusCode}) : {accessContext.StatusMessage}",
        Sources: Array.Empty<string>());
}

if (!accessContext.HasPermission("ai.scout.use"))
{
    return new AssistantResponse("Permission ai.scout.use requise.", Array.Empty<string>());
}

// Vérifier l'accès à une compétition avant d'interroger les stats
if (!accessContext.CanAccessCompetition(targetCompetitionId))
{
    return new AssistantResponse("Compétition hors de votre périmètre organisationnel.", Array.Empty<string>());
}

// Construire un AssistantContext certifié par le module Auth
AssistantContext verifiedAiCtx = accessContext.ToVerifiedAssistantContext()!;
```

```csharp
// Exemple 2 : Écoute de session dans un module UI (Membres 1, 2, 4)
var session = App.Services.GetRequiredService<ISessionService>();
session.SessionChanged += (_, _) =>
{
    if (!session.IsAuthenticated) { /* Masquer les vues protégées */ }
};
```

```csharp
// Exemple 3 : Consultation des clubs et compétitions par les autres modules
var clubService = App.Services.GetRequiredService<IClubService>();
var compService = App.Services.GetRequiredService<ILeagueCompetitionService>();

IReadOnlyList<ClubDto> clubs = await clubService.SearchAsync("Paris");
IReadOnlyList<CompetitionDto> comps = await compService.GetCompetitionsForClubAsync(clubs[0].Id);
```

### 5.3 Résultats des tests

Commande exécutée : `dotnet test Carreer_manager.Tests/Carreer_manager.Tests.csproj --no-restore -p:Platform=x64 -p:SelfContained=false`  
- **Total :** 22 tests exécutés  
- **Réussis :** 22  
- **Échoués / Ignorés :** 0  
- **Couverture fonctionnelle testée :** `AuthServiceTests` (9 cas), `SessionServiceTests` (2 cas), `IdentityAccessServiceTests` (4 cas), `AccountClubLeagueCompetitionTests` (7 cas incluant idempotence du seed, validation CRUD, gestion statuts/rôles/clubs).

### 5.4 Données fictives disponibles au démarrage (`MockDataSeeder`)

- **Ligues (5) :** Ligue 1 McDonald's, Premier League, LaLiga EA Sports, Serie A Enilive, Ligue 2 BKT.
- **Clubs (10) :** PSG, OM, AS Monaco, OL, Arsenal FC, Liverpool FC, Real Madrid CF, FC Barcelona, Inter Milan, AS Saint-Étienne.
- **Compétitions (6) :** Championnat de France Ligue 1, Coupe de France, UEFA Champions League, Premier League Championship, Campeonato Nacional de Liga, Tournoi International Espoirs U21.
- **Comptes de test (9) :**
  - `admin@careermanager.local` / `Admin@1234` (`Admin`, `Active`)
  - `sysadmin@careermanager.local` / `Admin@1234` (`SystemAdmin`, `Active`)
  - `moderator@careermanager.local` / `Demo@1234` (`DataModerator`, `Active`)
  - `scout@careermanager.local` / `Demo@1234` (`Scout`, `Active`, rattaché PSG + OM)
  - `manager@careermanager.local` / `Demo@1234` (`Manager`, `Active`, rattaché AS Monaco)
  - `analyst@careermanager.local` / `Demo@1234` (`VideoAnalyst`, `Active`, rattaché Arsenal FC)
  - `player@careermanager.local` / `Demo@1234` (`Player`, `Active`, lié au joueur Lucas Moreau / PSG)
  - `pending@careermanager.local` / `Demo@1234` (`Scout`, `PendingValidation`)
  - `suspended@careermanager.local` / `Demo@1234` (`Player`, `Suspended`)

### 5.5 État d'avancement des fonctionnalités

- **Terminées :**
  - Inscription avec validation stricte, hashage BCrypt (WorkFactor 12) et blocage d'auto-attribution des rôles admin.
  - Connexion, déconnexion, changement de mot de passe, gestion complète des codes d'erreur.
  - Gestion des sessions persistées SQLite (`UserSessions`) : durée 8h, renouvellement, validation en base, historique et révocation.
  - Service d'identité de confiance (`IIdentityAccessService`) pour le Membre 5 et les modules tiers.
  - Gestion de profil utilisateur et administration des comptes/rôles/rattachements clubs (`IAccountService`, `UsersAdminPage`).
  - Référentiel et CRUD complet des Ligues, Compétitions, Clubs et participations `CompetitionClubs` (`IClubService`, `ILeagueCompetitionService`).
  - Jeu de données fictives idempotent (`MockDataSeeder`) + préservation de toutes les tables SQLite des autres modules.
  - Interfaces WinUI 3 complètes avec gestion des erreurs, chargement et états vides.
  - Suite de 22 tests unitaires/d'intégration xUnit passants.
- **Partielles :**
  - Les photos de profil (`PhotoPath`) et logos (`LogoPath`) stockent et valident les chemins de fichiers ; un sélecteur de fichier (`FileOpenPicker`) et upload/copie locale pourront être ajoutés si souhaité.
  - Les statistiques de joueurs par compétition (`PlayerSeasonStats`) existent en schéma SQLite mais restent du périmètre du module Joueurs/Stats (Membre 2).
- **Non réalisées (hors périmètre / ou adaptations côté consommateurs) :**
  - Branchement effectif de `IIdentityAccessService` à l'intérieur de `ClientScoutAssistant` et `BackOfficeAdminAssistant` (code du Membre 5, volontairement non modifié ici).
  - Envoi d'emails réels de vérification / réinitialisation de mot de passe (hors périmètre offline SQLite actuel).
