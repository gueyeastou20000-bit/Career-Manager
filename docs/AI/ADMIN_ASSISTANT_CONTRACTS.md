# BackOffice Admin Assistant — Contrats d'intégration M5

> Document de référence pour l'intégration entre **M5 (IA & fonctionnalités avancées)**, **M3 (Authentification & Identité)** et **M4 (Données / UI / Persistance)**.

---

## 1. Architecture générale

L'architecture du module `Carreer_manager.Services.AI.Admin` sépare strictement :
- **Contrôle d'accès & identité** : `ICurrentIdentityProvider`, `AiAuthorizationService`, `IAiContextResourceAuthorizer` (`FailClosedAdminResourceAuthorizer` par défaut).
- **Accès aux données** : `IAdminAuditDataProvider` (adaptateur vers `AiContextEngine` via `AdminAuditContextDataProvider`). Aucun accès direct à SQLite depuis l'assistant.
- **Analyse métier** : `IDataQualityAnalyzer`, `IAnomalyDetectionService`.
- **Tickets & validation humaine** : `IAdminAuditTicketRepository`, `IAdminActionValidator` (`AdminActionValidator`).
- **Orchestration IA** : `IAiOrchestrator` + `IAiContextEngine` (minimisation des champs, séparation preuves/prompt).
- **Traçabilité** : `IAdminAuditLogger`.

```text
[IBackOfficeAdminAssistant]
   ├──> ICurrentIdentityProvider + AiAuthorizationService   (Identité & capacité)
   ├──> IAiContextResourceAuthorizer                        (Périmètre fail-closed)
   ├──> IAdminAuditDataProvider                             (Données autorisées & bornées)
   ├──> IDataQualityAnalyzer / IAnomalyDetectionService     (Constats structurés)
   ├──> IAdminAuditTicketRepository                         (Création PendingReview uniquement)
   ├──> IAiOrchestrator -> IAiContextEngine -> IAiProvider  (Synthèse consultative)
   └──> IAdminAuditLogger                                   (Journalisation sans secrets)

[IAdminActionValidator]
   ├──> ICurrentIdentityProvider + AiAuthorizationService   (Vérification approbateur)
   ├──> IAdminAuditTicketRepository                         (Transitions autorisées uniquement)
   └──> IAdminAuditLogger                                   (Traçabilité décision humaine)
```

---

## 2. Interfaces et responsabilités

| Interface | Namespace | Rôle principal | Méthodes |
| :--- | :--- | :--- | :--- |
| `IBackOfficeAdminAssistant` | `Carreer_manager.Services.AI.Admin.Contracts` | Point d'entrée d'audit administratif | `Task<AdminAuditResponse> RunAuditAsync(AdminAuditRequest? request, CancellationToken cancellationToken = default)` |
| `IAdminAuditDataProvider` | `Carreer_manager.Services.AI.Admin.Contracts` | Lecture bornée des données autorisées | `Task<AdminDataAccessResult> GetAuthorizedRecordsAsync(AdminAuditRequest request, UserIdentity trustedIdentity, CancellationToken cancellationToken = default)` |
| `IDataQualityAnalyzer` | `Carreer_manager.Services.AI.Admin.Contracts` | Détection d'anomalies de qualité | `Task<AdminAnalysisResult> AnalyzeAsync(IReadOnlyList<AdminAuditRecord> records, CancellationToken cancellationToken = default)` |
| `IAnomalyDetectionService` | `Carreer_manager.Services.AI.Admin.Contracts` | Détection d'anomalies comportementales/valeurs | `Task<AdminAnalysisResult> DetectAsync(IReadOnlyList<AdminAuditRecord> records, CancellationToken cancellationToken = default)` |
| `IAdminAuditTicketRepository` | `Carreer_manager.Services.AI.Admin.Contracts` | Persistance paginée des tickets IA | `CreateAsync`, `GetByIdAsync`, `SearchAsync`, `TryTransitionStatusAsync` |
| `IAdminActionValidator` | `Carreer_manager.Services.AI.Admin.Contracts` | Validation humaine des propositions | `Task<AdminValidationResult> ValidateDecisionAsync(AdminValidationDecisionRequest? request, CancellationToken cancellationToken = default)` |
| `IAdminAuditLogger` | `Carreer_manager.Services.AI.Admin.Contracts` | Journalisation sécurisée | `Task LogAsync(AdminAuditLogEntry entry, CancellationToken cancellationToken = default)` |

> **Note de compatibilité** : `Carreer_manager.Models.DataAuditTicket` et `Carreer_manager.Data.Repositories.Contracts.IDataAuditTicketRepository` restent intacts pour la persistance existante. Le module IA admin utilise `AdminAuditTicket` et `IAdminAuditTicketRepository`.

---

## 3. Modèles et DTO

### Contexte & Requête
- **`AdminAuditContext`** : `Guid RequesterId`, `UserRole? ClaimedRole = null` *(jamais utilisé comme preuve)*, `Guid? OrganizationId = null`, `Guid? ClubId = null`, `Guid? CorrelationId = null`, `DateTimeOffset? RequestedAt = null`.
- **`AdminPagination`** : `int PageSize = 20` (`1..50`), `int Offset = 0` (`0..1000`).
- **`AdminAuditFilter`** : `string? ResourceType`, `DateTimeOffset? FromDate`, `DateTimeOffset? ToDate`, `IReadOnlyList<string>? AllowedFields`.
- **`AdminAuditRequest`** : `AdminAuditType AuditType`, `AdminAuditContext Context`, `IReadOnlyList<Guid>? TargetResourceIds`, `AdminAuditFilter? Filter`, `AdminPagination? Pagination`, `string? Prompt` (`<= 512` caractères).
- **`AdminAuditRecord`** : `string ResourceType`, `Guid ResourceId`, `IReadOnlyDictionary<string, string?> Fields`, `DateTimeOffset? SourceTimestamp`.
- **`AdminDataAccessResult`** : `AdminDataAccessStatus Status` (`Success`, `NoData`, `Denied`, `Unavailable`, `InvalidRequest`, `Cancelled`, `Error`), `IReadOnlyList<AdminAuditRecord> Records`, `bool HasMore`, `string ReasonCode`.

### Résultats & Constats
- **`AdminOperationStatus`** : `Success`, `NoData`, `InsufficientData`, `Denied`, `InvalidRequest`, `Unavailable`, `Cancelled`, `Error`.
- **`AdminFindingSeverity`** : `Info`, `Low`, `Medium`, `High`, `Critical`.
- **`AdminConfidenceLevel`** : `Low`, `Medium`, `High`.
- **`AdminAnomalyClassification`** : `ConfirmedAnomaly`, `Suspicion`, `InsufficientInformation`.
- **`AdminEvidenceReference`** : `ResourceType`, `ResourceId`, `FieldOrCriterion`, `ObservedValue`, `SourceTimestamp`.
- **`AdminAnalysisFinding`** : `ResultId`, `FindingType`, `Severity`, `Confidence`, `Explanation`, `AffectedResourceIds`, `Evidence`, `AnomalyClassification`, `Recommendation`, `ProposedCorrection`.
- **`AdminAuditResponse`** : `Status`, `Summary`, `Findings`, `CreatedTickets`, `ReasonCode`, `CorrelationId`, `ProviderRequestId`.

### Tickets & Validation humaine
- **`AdminProposedCorrection`** : `TargetFields`, `InitialValues`, `ProposedValues`, `Justification` (aucune commande SQL exécutable).
- **`AdminAuditTicket`** : `Id`, `Title`, `Description`, `Category`, `Severity`, `Status`, `ResourceType`, `ResourceId`, `DetectedAt`, `DetectedBy`, `Evidence`, `ProposedCorrection`, `ConfidenceScore`, `CorrelationId`, `ReviewedBy`, `ReviewedAt`, `ReviewComment`, `DecisionHistory`.
- **`AdminValidationDecisionRequest`** : `Guid TicketId`, `AdminValidationDecision Decision` (`Approve`, `Reject`, `RequestRevision`), `string Justification` (`1..1000` caractères), `Guid? CorrelationId`.

---

## 4. Cycle de vie des `AdminAuditTicket`

Statuts : `PendingReview`, `Approved`, `Rejected`, `RevisionRequested`, `Applied`, `Failed`, `Cancelled`.

Transitions autorisées (`AdminTicketTransitions.CanTransition`) :
- `PendingReview` → `Approved` | `Rejected` | `RevisionRequested` | `Cancelled`
- `RevisionRequested` → `PendingReview` | `Approved` | `Rejected` | `Cancelled`
- `Approved` → `Applied` | `Failed` | `Cancelled`
- `Rejected`, `Applied`, `Failed`, `Cancelled` → états terminaux (aucune transition).

> **Règle critique** : `Approved` signifie uniquement qu'un administrateur autorisé a validé la proposition. L'application effective (`Applied`) relève d'une étape métier distincte et contrôlée.

---

## 5. Règles d'autorisation, identité M3 et règle hybride DataModerator

### 5.1 Contrat d'identité M3 et adaptateur
- Le contrat M3 (`IIdentityAccessService.GetCurrentContextAsync(CancellationToken)`) est représenté côté M5 par `IM3IdentityAccessService` et `M3IdentityContext` (`Services/AI/Admin/Identity/M3IdentityContracts.cs`).
- `M3CurrentIdentityProviderAdapter` implémente `ICurrentIdentityProvider` au-dessus de `IM3IdentityAccessService` en mode **fail-closed** : toute identité absente, non authentifiée (`IsAuthenticated == false` ou `StatusCode != Authenticated`), inactive (`IsAccountActive == false` ou `AccountStatus != Active`), ou tout rôle non mappable retourne `null`.
- `ClaimedRole`, `AssistantContext.RequesterRole`, le rôle déclaré dans un prompt ou `ToVerifiedAssistantContext()` sans vérification du contexte M3 complet ne sont **jamais** utilisés comme preuve d'autorisation.

### 5.2 Mapping canonique des rôles (`M3RoleMapper`)
L'enum historique `Carreer_manager.Enums.UserRole` (`Scout = 0 .. SystemAdmin = 5`) et l'enum canonique M3 `M3CanonicalRole` / `Carreer_manager.Domain.Enums.UserRole` (`Player = 0 .. SystemAdmin = 7`) ont des valeurs numériques incompatibles. Tout cast numérique est interdit :

| Rôle canonique M3 | Valeur M3 | Rôle M5 (`UserRole`) | Accès Admin AI |
|---|---|---|---|
| `Player` | `0` | `UserRole.Player` (`3`) | Refusé (`Denied`) — jamais mappé vers `Scout` (`0`) |
| `Scout` | `1` | `UserRole.Scout` (`0`) | Refusé (`Denied`) |
| `Manager` | `2` | `UserRole.Manager` (`2`) | Refusé (`Denied`) |
| `Analyst` | `3` | *Aucun équivalent legacy* (`false`) | Refusé (`Denied`) |
| `VideoAnalyst` | `4` | `UserRole.VideoAnalyst` (`1`) | Refusé (`Denied`) |
| `DataModerator` | `5` | `UserRole.DataModerator` (`4`) | Autorisé sous règle hybride |
| `Admin` | `6` | *Aucun équivalent legacy* (`false`) | Refusé côté legacy tant que `Enums.UserRole` n'est pas unifié (évite toute confusion avec `DataModerator`/`SystemAdmin`) ; géré distinctement dans `M3AdminResourceAuthorizer` |
| `SystemAdmin` | `7` | `UserRole.SystemAdmin` (`5`) | Autorisé selon règles M3 (`ai.admin.use`) |

### 5.3 Règle hybride `DataModerator` et périmètres (`M3AdminResourceAuthorizer`)
- **Permission requise** : `"ai.admin.use"` (`M3AdminPermissions.AiAdminUse`).
- **Périmètre par défaut (`DataModerator`)** : strictement **organisationnel** (`OrganizationId` obligatoire et non vide). Lorsque `ClubId` est ciblé, le club doit figurer dans `AttachedClubIds` **et** son appartenance à `OrganizationId` doit être prouvée par `IClubOrganizationVerifier` (sans confondre `ClubId` et `OrganizationId` ; sans vérifieur, l'accès reste `Unverifiable` / `Unavailable`).
- **Accès global (`DataModerator`)** : interdit par défaut, **même si `HasGlobalScope == true`** dans M3 (`IdentityAccessService.BuildContextForUserIdAsync`). L'accès global exige la présence explicite d'une permission dédiée (`"audit.global"` — `M3AdminPermissions.ProposedGlobalAuditScope`) en plus de `HasGlobalScope == true`.
- **Contrat M3 manquant** : M3 (`IdentityAccessService.ResolvePermissions`) ne définit pas encore la permission `"audit.global"` (seules `"ai.admin.use"`, `"audit.read"`, `"audit.write"` existent, et elles ne confèrent pas d'accès global). Tant que M3 n'émet pas `"audit.global"`, tout `DataModerator` reste borné à son organisation et ses clubs rattachés.
- **Comportement fail-closed** : l'absence d'organisation vérifiable (`OrganizationId == null`) pour un `DataModerator` sans permission globale entraîne `Denied` ; l'absence de cible organisation/club sur le descripteur entraîne `Unavailable` (`CannotVerify`). Aucune donnée n'est lue et aucun appel LLM n'est émis pour `Denied` ou `Unavailable`.
- **Erreurs et annulation** : toute exception interne est convertie en `AdminOperationStatus.Error` avec `ReasonCode` stable sans fuite de secrets ; tout `CancellationToken` annulé retourne `AdminOperationStatus.Cancelled`.

---

## 6. Responsabilités futures de M3 et M4

- **M3 (Authentification & Périmètre)** :
  - Fournir l'implémentation de production de `ICurrentIdentityProvider`.
  - Définir les revendications/affectations permettant de remplacer `FailClosedAdminResourceAuthorizer` par un contrôleur vérifiable.
- **M4 (Persistance & UI)** :
  - Implémenter `IAdminAuditDataProvider` sur les dépôts autorisés avec filtrage strict des champs.
  - Implémenter `IAdminAuditTicketRepository` et `IAdminAuditLogger`.
  - Implémenter l'exécution contrôlée des tickets `Approved` → `Applied` / `Failed` après validation humaine.

---

## 7. Exemple de parcours d'intégration

1. L'administrateur déclenche un audit (`AdminAuditRequest` avec `AdminAuditType.DataQuality` et `AdminPagination(20, 0)`).
2. `BackOfficeAdminAssistant.RunAuditAsync` vérifie l'identité via `ICurrentIdentityProvider` et les permissions via `AiAuthorizationService`.
3. `IAiContextResourceAuthorizer.CheckAsync` valide le périmètre.
4. `IAdminAuditDataProvider.GetAuthorizedRecordsAsync` retourne les enregistrements autorisés et bornés.
5. `IDataQualityAnalyzer.AnalyzeAsync` produit des constats avec preuves et propositions structurées.
6. `IAdminAuditTicketRepository.CreateAsync` enregistre les tickets en statut `PendingReview`.
7. `IAiOrchestrator.ExecuteAsync` génère une synthèse consultative via `AiContextEngine`.
8. Un administrateur soumet sa décision à `IAdminActionValidator.ValidateDecisionAsync` (`Approve` / `Reject` / `RequestRevision`).
