# Audit et proposition de conception du Context Engine

**Projet :** Career Manager — Membre 5, IA et fonctionnalités avancées
**Nature du travail :** audit et conception en lecture seule, sans implémentation du Context Engine
**Date :** 6 décembre 2026

## Constat central

Le dépôt contient les modèles des neuf familles de données demandées et une migration SQLite initiale qui crée les tables correspondantes. Il ne contient toutefois que trois contrats de repository spécialisés : joueurs, rapports de scouting et tickets d’audit. Il n’existe pas de repository de lecture pour les statistiques, performances, événements de terrain, clubs, ligues ou utilisateurs. Les contrats existants ne font pas d’autorisation ni de filtrage selon l’organisation du demandeur. En conséquence, la présence d’une relation ou d’une permission fonctionnelle ne suffit pas à autoriser la transmission d’une ressource au modèle.

Ce document décrit le code audité et une architecture proposée. Les types du Context Engine cités ci-dessous ne sont pas encore présents dans le dépôt.

## Inventaire des données réellement présentes

### Player

`Models/Player.cs` porte `Id`, `ClubId` nullable, nom complet, date de naissance, poste, pied fort, un libellé textuel `CurrentClub`, chemin et date de mise à jour de photo, et `ValidationStatus` (`PendingVerification`, `Verified`, `Rejected`, `Archived`). Le schéma a une clé étrangère `Players.ClubId → Clubs.Id` avec `ON DELETE SET NULL`.

`IPlayerRepository` / `SqlitePlayerRepository` exposent `GetById`, `GetAll`, `Search(name, clubId, status)`, `GetByClubId`, ainsi que des opérations d’écriture. Les lectures ne prennent aucun principal, rôle, organisation ou critère d’autorisation. `GetAll()` retourne tous les joueurs. Les filtres de recherche sont facultatifs et représentent des critères de recherche, pas des contrôles d’accès. La date de naissance, le nom et les chemins de photo sont des données personnelles ou des métadonnées personnelles. Une photo elle-même n’est pas stockée par ce modèle.

### PlayerSeasonStat

`Models/PlayerSeasonStat.cs` contient joueur, saison, compétition, matches/minutes, buts, passes décisives, passes progressives, taux de passes réussies, xG, distance parcourue et `UpdatedAt`. Il expose aussi un calcul dérivé par 90 minutes, ramené à zéro si les minutes sont nulles ou négatives.

`PlayerSeasonStats.PlayerId` est une clé étrangère vers `Players.Id` avec suppression en cascade. Une contrainte unique existe sur `(PlayerId, Season, Competition)`. Il n’existe aucun contrat ou repository dédié trouvé dans le projet. Ces données sportives ne sont pas nécessairement des données personnelles directes, mais leur agrégation à un profil individuel peut être confidentielle ou sensible pour le scouting. Les champs numériques ne portent pas dans le schéma une politique de visibilité.

### MatchPerformance

`Models/MatchPerformance.cs` contient `Id`, `PlayerId`, date, adversaire, minutes, buts, passes décisives, passes progressives, xG et distance. `MatchPerformances.PlayerId` référence `Players.Id` avec suppression en cascade.

Aucun repository de performances n’est présent. Le modèle ne contient ni identifiant distinct de match, ni compétition, ni club, ni métadonnées d’accès. Il ne faut pas déduire ces relations à partir du nom de l’adversaire ou de la date. Ces données peuvent révéler le profil individuel de performance et le contexte sportif.

### PitchEvent

`Models/PitchEvent.cs` contient identifiant, `MatchPerformanceId`, type d’événement, coordonnées de départ et d’arrivée, et seconde de vidéo. La table `PitchEvents` référence `MatchPerformances.Id` avec suppression en cascade.

Aucun contrat ou repository d’événements n’est présent. Les coordonnées et horodatages peuvent révéler des séquences de jeu ou des analyses vidéo. Aucun lien de propriété ou d’organisation n’est disponible dans ce modèle.

### ScoutingReport

`Models/ScoutingReport.cs` contient joueur, auteur, date, évaluations technique/tactique/physique/mentale et notes qualitatives. Le schéma lie `PlayerId` à `Players.Id` (suppression en cascade) et `AuthorId` à `Users.Id` (`ON DELETE RESTRICT`).

`IScoutingReportRepository` / `SqliteScoutingReportRepository` proposent `GetById`, `GetByPlayerId` et `Add`. Les lectures ne contrôlent ni identité, ni rôle, ni organisation, ni propriété de la ressource. Les évaluations et notes qualitatives sont confidentielles par nature fonctionnelle dans ce projet ; elles ne doivent pas être ajoutées au contexte par défaut, ni lues avant un contrôle de permission et de périmètre.

### Club

`Models/Club.cs` contient identifiant, `LeagueId` nullable, nom, pays, ville, chemin et date de mise à jour du logo. `Clubs.LeagueId` référence `Leagues.Id` avec suppression à `NULL`. Aucun repository de clubs n’est défini. Le modèle ne contient pas d’`OrganizationId`, de propriétaire, ni de règle de visibilité. Le nom et les informations géographiques peuvent être sensibles dans un contexte de scouting même s’ils ne sont pas en soi des identifiants personnels.

### League

`Models/League.cs` contient identifiant, nom, pays, niveau (`Tier`), chemin et date du logo. Aucun repository de ligues n’est défini. Le modèle ne contient pas de relation d’organisation, de règle de publication ou de contrôle de visibilité.

### User

`Models/User.cs` contient identifiant, `OrganizationId` nullable, `LinkedPlayerId` nullable, nom complet, courriel, chemin et date de photo, rôle (`UserRole`) et état actif. La table `Users` conserve ces champs, mais aucune table `Organizations` n’est créée par la migration auditée. `OrganizationId` est une valeur nullable sans clé étrangère dans le schéma. `LinkedPlayerId` n’a pas de clé étrangère vers `Players`. Aucun contrat/repository utilisateur n’a été trouvé. Le modèle ne contient ni mot de passe ni session dans le schéma examiné. Nom, courriel, photo, rôle et appartenance organisationnelle sont des informations à exclure d’un prompt ordinaire, sauf nécessité explicitement autorisée.

### DataAuditTicket

`Models/DataAuditTicket.cs` contient ticket, administrateur assigné nullable, nom textuel d’entité cible, identifiant cible, description d’anomalie, statut (`Open`, `InReview`, `Resolved`, `Dismissed`) et date. `AssignedAdminId` référence `Users.Id` avec suppression à `NULL`. Le couple `TargetEntity` / `TargetId` n’a pas de clé étrangère vers l’entité cible.

`IDataAuditTicketRepository` / `SqliteDataAuditTicketRepository` proposent `GetById`, `GetByStatus`, `Add` et `Update`. Les lectures par statut ne prennent aucun argument d’autorisation. Une description d’anomalie peut contenir des données personnelles ou confidentielles ; son contenu doit être traité comme non fiable. Cette table représente des tickets d’audit/anomalie, pas un journal d’événements d’accès. Aucun modèle ou repository de journal d’audit général n’a été trouvé.

## Relations et limites structurelles

La migration enregistrée par `DatabaseInitializer` est `InitialSchemaMigration` version 1. Les relations disponibles sont : `Club → League`, `Player → Club`, `PlayerSeasonStat → Player`, `MatchPerformance → Player`, `PitchEvent → MatchPerformance`, `ScoutingReport → Player`, `ScoutingReport → User` et `DataAuditTicket → User` pour l’administrateur assigné.

Les limites déterminantes pour l’autorisation sont les suivantes :

- Il n’y a pas de table Organization et `Club` n’a pas de `OrganizationId`. On ne peut donc pas calculer une organisation propriétaire à partir d’un club ou d’un joueur.
- Le lien `User.OrganizationId` est un identifiant sans relation garantie dans le schéma. Un lien `User.LinkedPlayerId` est aussi sans contrainte de clé étrangère.
- Les repositories joueurs, rapports et tickets ne reçoivent pas d’identité et ne filtrent pas les ressources par utilisateur ou organisation.
- Plusieurs tables possèdent des données, mais aucun repository de lecture correspondant n’existe pour le Context Engine.
- Les statuts de validation des joueurs ne constituent pas à eux seuls une politique de publication. Aucune correspondance « Verified = public » n’est établie dans les sources auditées.
- Aucun journal d’audit général ni mécanisme de traçabilité des accès au fournisseur IA n’a été repéré.

La conséquence opérationnelle est importante : si une demande exige une limite d’organisation, de club ou de joueur que le système ne peut pas vérifier, la récupération doit être refusée ou rester sans données. Une absence d’organisation ne doit jamais élargir le périmètre.

## Catégories de contexte envisagées

**Scout.** Une demande pourrait inclure des champs de profil nécessaires du joueur, des statistiques saisonnières, performances, événements de match, et des synthèses de rapports. Le droit `UseScoutAssistant`, `SearchPlayers`, `ComparePlayers` ou `ReadScoutingReportSummaries` peut être évalué par `AiAuthorizationService`, mais ce service vérifie aujourd’hui des capacités par rôle et ne vérifie pas la propriété de la ressource. Les rapports ne sont donc pas sûrs à récupérer pour un joueur donné tant que le contrôle de périmètre n’est pas défini. Les données stats, match et événements n’ont en outre aucun repository adapté.

**Admin.** Les tickets sont les seules données d’anomalies munies d’un repository dans cette liste. Il n’existe pas de journal général d’accès ni de pipeline réel de détection d’anomalies. Les permissions Admin existantes sont des capacités fonctionnelles, pas un accès global garanti à toutes les entités. Le Context Engine devra seulement produire un contenu à examiner : toute proposition de correction reste soumise à validation humaine et aucun chemin d’écriture ne devrait lui être donné.

**Public et utilisateur simple.** Aucune politique de publication, vue publique ou repository public filtré n’a été trouvé. Les statuts `Verified`, `PendingVerification`, `Rejected` et `Archived` ne doivent pas être interprétés comme une règle d’exposition publique sans décision produit/sécurité formelle. Cette catégorie reste une perspective et ne doit fournir aucune donnée réelle avant définition de ses règles.

Les assistants actuels sont provisoires. `ClientScoutAssistant` refuse seulement le rôle `Player` transmis par `AssistantContext` dans `AskAsync`, tandis que `BackOfficeAdminAssistant` examine le rôle transmis dans le même type. Ils ne sont pas raccordés à `ICurrentIdentityProvider`, `AiAuthorizationService`, à un provider de données ou à OpenRouter. Leurs réponses et listes d’assistants ne prouvent pas qu’une fonction ou lecture de données existe réellement.

## Proposition de contrats — non implémentés

Tous les types ci-dessous sont des propositions de conception, pas des types actuels. Les contrats devraient être dans un espace de noms dédié, par exemple `Carreer_manager.Services.AI.Context`, sans référence à SQLite ni à `Microsoft.Data.Sqlite`.

### `AiContextRequest`

Représente une intention de contexte : opération/capacité demandée, références de ressources cibles, paramètres minimaux de la tâche et éventuellement une fenêtre temporelle bornée. Ne pas accepter `RequesterRole` comme preuve. Les GUID ou filtres fournis par l’appelant sont des demandes de ressource, pas la preuve que la ressource est accessible. Le service de contexte obtient l’identité via `ICurrentIdentityProvider`, pas depuis une propriété libre du DTO.

### `IAiContextEngine`

Point d’entrée asynchrone et central, par exemple `BuildAsync(request, cancellationToken)`. Il orchestre la validation de demande, l’obtention de l’identité, l’autorisation, la résolution de ressource, la récupération contrôlée, le filtrage/minimisation et la construction du résultat. Il ne doit ni connaître les tables SQL ni appeler lui-même OpenRouter. Il doit respecter l’annulation à chaque phase.

### `AiContextResult`

Résultat typé contenant une décision/raison de refus explicite, zéro ou plusieurs sections sûres, et des métadonnées d’origine suffisantes pour audit interne. Un refus, une erreur de périmètre, ou l’absence de données retourne zéro section. Il ne doit pas exposer de clé API ni de détails confidentiels de diagnostic au prompt.

### `AiContextSection`

Unité cohérente de contexte, par exemple profil autorisé, statistiques bornées, résumé d’un rapport ou ticket réduit. Chaque section doit porter une classification/sensibilité interne, une taille contrôlée, une provenance et un ensemble de champs préalablement allowlistés. Cette classification et ces métadonnées ne doivent pas être automatiquement copiées dans le contenu envoyé au fournisseur.

### `AiContextSource`

Description de provenance interne : type logique, identifiant de référence, date/actualité si disponible, et système fournisseur logique. Les références doivent permettre de retracer l’origine sans exposer les chemins locaux, données privées inutiles ou identifiants de compte au modèle. Ne pas fabriquer une date de fraîcheur lorsqu’elle n’existe pas ; plusieurs modèles ont `UpdatedAt`, les rapports ont `CreatedAt`, les autres sources n’ont pas toutes un timestamp.

### `AiContextPolicy`

Politique déterminée par le serveur, non fournie ou élargie par l’interface. Elle définit les capacités et types de ressource admissibles, les catégories/colonnes allowlistées, les exclusions et masquages, le comportement fail-closed si le périmètre est invérifiable, les limites d’éléments/texte/tokens, la fraîcheur et la gestion des erreurs. La politique publique doit rester inactive jusqu’à définition formelle des champs publics.

### `IAiContextDataProvider`

Abstraction d’accès aux données, indépendante du moteur SQL. Elle devrait fournir des opérations bornées par ressource et requête typée plutôt qu’un accès générique `GetAll()`. La future implémentation SQLite peut être un adaptateur derrière ce contrat, mais les requêtes elles-mêmes doivent appliquer les filtres d’accès pertinents. Les repositories actuels n’offrent pas ces contrôles ; les envelopper tels quels ne créerait pas une isolation sécurisée.

### Dépendances et frontière avec les autres services

`IAiContextEngine` dépendrait de `ICurrentIdentityProvider`, `AiAuthorizationService`, `IAiContextDataProvider`, `AiContextPolicy` et d’un composant pur de validation/minimisation. Il ne dépendrait ni de WinUI ni de SQLite. Il renverrait le contexte à un futur AI Orchestrator, qui construirait le message de modèle puis appellerait `IAiProvider`. L’AI Orchestrator n’est pas conçu ni implémenté dans cette mission. L’intégration réelle du provider d’identité dépend de l’adaptateur du système commun Membre 3.

## Pipeline proposé

```mermaid
flowchart LR
    A[Demande utilisateur] --> B[Valider forme et taille de la demande]
    B -->|invalide| X[Refus : aucune donnée]
    B --> C[ICurrentIdentityProvider]
    C -->|absente / erreur / annulation| X
    C --> D[AiAuthorizationService : capacité requise]
    D -->|refus| X
    D --> E[Résolution de ressource et contrôle de propriété]
    E -->|organisation, club ou joueur invérifiable| X
    E --> F[IAiContextDataProvider : lectures ciblées]
    F -->|hors périmètre / erreur / annulation| X
    F --> G[Validation, classification et filtrage]
    G -->|données confidentielles ou mal formées| H[Exclure / refuser selon la politique]
    G --> I[Minimisation, masquage, limites de taille]
    H --> I
    I -->|vide ou trop volumineux| X
    I --> J[Construction AiContextResult]
    J --> K[Futur AI Orchestrator]
    K --> L[IAiProvider]
```

L’ordre de sécurité est impératif : authentifier, autoriser la capacité, vérifier le périmètre de la ressource, puis seulement lire. Une vérification de permission seule ne permet pas l’accès à une ressource. N’effectuer aucun fallback à `GetAll()` si une recherche ciblée échoue. Ne jamais passer des rapports privés, courriels, chemins de photo ou descriptions non filtrées au modèle par défaut. Aucun prompt/context ne contient de secrets provider. Les champs libres (notes, description d’anomalie, requête utilisateur) sont des données non fiables pouvant contenir des instructions malveillantes ; elles ne doivent pas devenir des règles d’autorisation. Les risques d’injection, de divulgation d’informations sensibles et d’excès d’agence figurent dans les catégories OWASP GenAI 2026 [1]. La séparation gouvernance/risque, mesure et contrôle est également cohérente avec les ressources volontaires NIST AI RMF et son profil GenAI [2] [3].

## Tests à prévoir avant toute récupération réelle

Tous les tests peuvent utiliser des fournisseurs d’identité et de données en mémoire ; aucune clé OpenRouter ni requête réseau n’est nécessaire.

1. Identité absente ou non authentifiée : refus, fournisseur de données jamais appelé.
2. Capacité refusée/inactive : refus, données jamais récupérées.
3. Identité authentifiée mais joueur/club hors périmètre : refus fail-closed, y compris identifiant valide fourni par l’interface.
4. Organisation manquante ou non vérifiable : aucune interprétation « accès global », aucune donnée transmise.
5. Scouting reports : aucune lecture/transmission sans autorisation et contrôle de propriété effectifs.
6. Exclusion de données confidentielles : courriel, photo, notes privées ou champs hors allowlist absents du contexte.
7. Contexte vide : résultat vide explicite, aucun appel fournisseur IA.
8. Limite du contexte : cap sur le nombre d’éléments, caractères/tokens et comportement déterministe de troncation/refus.
9. Données mal formées : rejet ou omission contrôlée, sans fuite de valeurs brutes dans logs/prompt.
10. Annulation à chaque phase : propagation, aucune étape suivante ni transmission partielle.
11. Erreur du provider de données : erreur contrôlée et aucune génération IA.
12. Requête textuelle/notes contenant une injection : les données restent non fiables, ne changent ni permission, ni filtres, ni outils disponibles.
13. Provenance : les sections ne contiennent que les identifiants/sources attendus et n’inventent pas des références.
14. Admin en lecture seule : un ticket peut être résumé si autorisé, mais aucune mutation de ticket ou joueur n’est effectuée.
15. Non-régression : rôle de contexte UI privilégié avec identité Player du provider reste refusé.

## Dépendances bloquantes et décisions nécessaires

Avant tout accès aux données réelles, il faut définir et implémenter un modèle de propriété exploitable : table/contrat d’organisation si nécessaire, relation Club→Organisation, relation claire des ressources au périmètre d’organisation, et règles de visibilité de ressources. La responsabilité du modèle de compte et des sessions reste celle du Membre 3 ; le module IA devra ajouter son adaptateur, pas exiger une réécriture de son authentification.

Il faut également décider qui peut voir les profils joueurs, quelles validations rendent un profil public, si les données de scouting sont confidentielles par défaut, quelles données publiques existent réellement, les durées de conservation et de minimisation, ainsi que le niveau de traçabilité exigé pour les accès envoyés à un provider externe. Il faut créer des contrats de lecture ciblée pour les statistiques, performances, événements, clubs, ligues et utilisateurs utiles, et des requêtes scoping pour les repositories existants. Les rapports d’audit doivent distinguer les tickets d’anomalie d’un journal général d’accès.

L’absence d’une de ces garanties ne doit pas être contournée par une recherche globale ou un `GetAll()`. OWASP souligne notamment la divulgation sensible, les injections et l’excès d’agence dans les systèmes LLM [1] ; NIST propose un cadre volontaire de gestion du risque pour l’IA et un profil spécialisé GenAI [2] [3]. Ces références soutiennent l’approche « filtrer et autoriser avant l’appel modèle », mais ne remplacent pas les décisions de politique métier absentes du dépôt.

## Fichiers susceptibles d’être concernés par une future implémentation

Ce sont des candidats, pas des fichiers modifiés dans cette mission :

- Nouveaux contrats/propositions sous `Carreer_manager/Services/AI/Context/` : `IAiContextEngine.cs`, `AiContextRequest.cs`, `AiContextResult.cs`, `AiContextSection.cs`, `AiContextSource.cs`, `AiContextPolicy.cs` et `IAiContextDataProvider.cs`.
- Adaptateur du système d’identité Membre 3 dans le module IA, après livraison et audit de ses interfaces.
- Contrats ciblés de lecture et adaptateurs d’accès dans `Carreer_manager/Data/Repositories/Contracts/` et `.../SQLite/` ; tables manquantes nécessiteraient décisions et migrations séparées, hors de ce plan.
- Intégration de dépendances/tests au projet `tests/Carreer_manager.RepositoryTests/`, avec providers simulés.
- Éventuelles décisions de schéma : migrations dédiées ultérieures seulement après validation de M5/M3 et de la propriété organisationnelle.

Aucun fichier de cette liste n’a été créé ou modifié pour cette mission. Aucun assistant n’a été connecté et aucun AI Orchestrator n’a été commencé.

## Sources externes

Les observations de données et de relations de ce rapport proviennent des sources du dépôt indiquées dans chaque section. Les sources externes ci-dessous appuient uniquement les recommandations générales de gestion de risques IA.

[1]: https://genai.owasp.org/top-10-for-llm-applications-2026/ "OWASP Top 10 for LLM Applications 2026"
[2]: https://www.nist.gov/publications/artificial-intelligence-risk-management-framework-generative-artificial-intelligence "NIST Generative AI Profile"
[3]: https://www.nist.gov/itl/ai-risk-management-framework "NIST AI Risk Management Framework"
