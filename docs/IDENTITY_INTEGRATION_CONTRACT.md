# Identity Integration Contract
## Career Manager — Contrat d'intégration de l'identité et de l'autorisation

**Responsable :** Membre 5 — Intelligence artificielle et fonctionnalités avancées

**Objectif :** permettre au développement IA de progresser indépendamment du module d'authentification, tout en garantissant une intégration future sans imposer de modifications au travail du Membre 3.

---

## 1. Principe fondamental

Le module IA ne doit pas développer un système d'authentification concurrent.

Le module IA doit dépendre d'un contrat d'identité et d'autorisation indépendant de l'implémentation technique de l'authentification.

Lorsque le Membre 3 livrera son module, une couche d'adaptation sera créée ou ajustée afin de relier son système au contrat attendu par le module IA.

**L'adaptation doit être réalisée du côté du module IA, sans imposer une modification de l'architecture du Membre 3.**

## 2. Séparation des responsabilités

### Identity Access

Responsabilité du système d'authentification commun.

Le module IA attend de pouvoir obtenir une identité authentifiée contenant au minimum :

- Identifiant stable de l'utilisateur.
- Statut d'authentification.
- Statut actif ou désactivé.
- Rôle ou informations de permissions.
- Organisation éventuelle.
- Joueur associé, le cas échéant.

Le module IA ne doit jamais considérer une identité ou un rôle transmis librement par l'interface comme une preuve d'authentification.

### Authorization Service

Responsabilité du contrôle des permissions.

Il doit pouvoir vérifier :

- Si l'utilisateur peut utiliser une fonctionnalité.
- Si son rôle permet l'opération demandée.
- Si la ressource appartient à son périmètre d'accès.
- Si les informations demandées sont publiques ou privées.
- Si l'opération nécessite une validation humaine.

Les contrôles doivent être effectués côté service, avant l'accès aux données et avant l'appel au fournisseur IA.

### Context Engine

Responsabilité de la préparation des données.

Il doit :

- Récupérer uniquement les données autorisées.
- Respecter les limites organisationnelles.
- Séparer les informations publiques et confidentielles.
- Réduire les données personnelles transmises au modèle.
- Construire un contexte adapté à la tâche demandée.

### AI Orchestrator

Responsabilité de la coordination des services IA.

Il doit recevoir une demande autorisée, préparer le contexte, sélectionner l'assistant et appeler le fournisseur IA via l'abstraction existante.

## 3. Catégories fonctionnelles d'utilisateurs

Les catégories suivantes constituent une proposition fonctionnelle à intégrer sans imposer de nouveaux rôles au système commun :

- Visiteur : consultation des données rendues publiques.
- Utilisateur simple : consultation des scores, informations et joueurs accessibles.
- Joueur : consultation de ses propres informations autorisées.
- Scout : recherche et analyse de joueurs.
- Analyste vidéo : analyse des performances.
- Manager : fonctions de gestion autorisées.
- Modérateur de données : audit et contrôle qualité.
- Administrateur système : administration globale.

La correspondance entre ces catégories et les rôles définitifs sera établie lors de l'intégration avec le système commun.

## 4. Règles de sécurité obligatoires

1. Une identité non authentifiée ne doit jamais accéder aux fonctionnalités privées.
2. Un utilisateur désactivé ne doit pas pouvoir utiliser les fonctionnalités protégées.
3. Le rôle fourni par l'interface ne constitue jamais une autorisation suffisante.
4. Les données privées d'une organisation ne doivent pas être accessibles à une autre organisation sans permission explicite.
5. Les utilisateurs simples ne doivent pas accéder aux rapports de scouting confidentiels.
6. Les clés du fournisseur IA ne doivent jamais être exposées à l'interface.
7. Admin AI ne doit pas appliquer directement une modification administrative.
8. Toute modification administrative proposée doit suivre un processus de validation humaine et de traçabilité.

## 5. Règles de collaboration entre membres

Le Membre 5 peut développer indépendamment :

- Le contrat d'identité attendu par le module IA.
- Les abstractions d'autorisation nécessaires.
- Le Context Engine.
- L'AI Orchestrator.
- Scout AI.
- Admin AI.
- Les tests unitaires des contrats et des règles de sécurité.

Le Membre 5 ne doit pas :

- Remplacer le système d'authentification du Membre 3.
- Imposer un modèle de session particulier.
- Modifier les mécanismes de connexion du Membre 3 sans accord.
- Introduire un second système de comptes.
- Modifier les interfaces communes uniquement pour faciliter son propre développement.

## 6. Intégration future

À la livraison du Membre 3 :

1. Auditer les interfaces, modèles et mécanismes d'authentification livrés.
2. Identifier les correspondances avec le contrat d'identité.
3. Développer l'adaptateur nécessaire dans le module IA.
4. Vérifier les autorisations et les périmètres d'accès.
5. Ajouter des tests d'intégration.
6. Confirmer que le module IA utilise le système commun sans le remplacer.

## 7. Critère d'acceptation

Le module IA doit pouvoir fonctionner avec le système commun d'identité sans dépendre directement de son implémentation interne.

Une évolution du mécanisme d'authentification ne doit pas nécessiter une réécriture de Scout AI, Admin AI, du Context Engine ou de l'AI Orchestrator.


## 8. Contrats effectivement implémentés

Le code `Carreer_manager/Services/AI/Authorization/IdentityAuthorization.cs` définit `UserIdentity`, `ICurrentIdentityProvider`, `AiPermission`, `AiResourceDescriptor`, `AuthorizationDecision`, `AuthorizationDenialReason` et `AiAuthorizationService`. Le fournisseur asynchrone est la seule source d’identité consultée par le service. L’adaptateur futur du Membre 3 devra construire l’identité depuis son système commun. Une valeur d’identité transmise par l’interface ne doit pas être utilisée à cette fin.

Les champs de `UserIdentity` couvrent l’identifiant stable, les états authentifié/actif, le rôle existant, ainsi que les identifiants d’organisation et de joueur facultatifs. Le contexte de ressource accepte des références organisation, club, joueur et ressource, mais ces champs ne sont actuellement pas des contrôles d’accès.

## 9. Permissions actuellement accordées

- `UseScoutAssistant`, `SearchPlayers`, `ComparePlayers` et `ReadScoutingReportSummaries` sont accordées au rôle existant `Scout`.
- `UseAdminAssistant`, `DetectDataAnomalies`, `ProposeDuplicateMerges` et `ReadAuditLogSummaries` sont accordées aux rôles existants `DataModerator` et `SystemAdmin`.
- `Player`, `VideoAnalyst` et `Manager` ne reçoivent aucune de ces permissions dans cette première politique. Leur éventuel accès nécessite une décision explicite et des tests ultérieurs.

Toute identité absente, non authentifiée, inactive, ou dont l’identifiant/rôle est invalide est refusée. Les refus sont distingués par `AuthorizationDenialReason`. Les erreurs et annulations provenant du fournisseur asynchrone sont propagées. Une vérification de permission IA n’applique aucune modification administrative ; ce service n’effectue que la décision d’autorisation.

## 10. Limites de périmètre

Le service ne prétend pas isoler les organisations, clubs ou joueurs. Le schéma ne relie pas les clubs aux organisations et aucune vérification de propriété de ressource n’est implémentée. Une organisation absente reste représentable. Une capacité accordée ne garantit pas l’accès à une ressource. Les futurs services d’accès aux données devront vérifier les droits de propriété organisation, club et joueur avant toute transmission des données au Context Engine ou au fournisseur IA.

Les assistants existants conservent leurs signatures et leur comportement provisoire. Ils ne sont pas encore câblés au fournisseur d’identité ou à `AiAuthorizationService`. Le contrôle de rôle actuellement dans leurs méthodes n’est pas remplacé par cette fondation et ne doit pas être interprété comme une autorisation de production. Aucun appel OpenRouter n’est ajouté ici.

## 11. Tests

Les tests indépendants sont dans `tests/Carreer_manager.RepositoryTests/IdentityAuthorizationTestSuite.cs`. Ils utilisent uniquement un fournisseur d’identité simulé et sont exécutés par le programme de tests existant, sans clé réelle ni appel réseau. Ils couvrent la matrice complète des permissions pour chaque rôle défini, les identités absentes, non authentifiées, désactivées ou invalides, ainsi que la permission inconnue sans résolution du fournisseur. Le test du contexte falsifié construit séparément un `AssistantContext` portant `SystemAdmin` et fournit au service une identité `Player` : le service est appelé sans recevoir ce contexte, consulte le fournisseur et refuse les permissions. Ce test ne vérifie pas l’intégration d’un assistant. Les assistants ne sont pas encore connectés à `AiAuthorizationService`. Les tests couvrent aussi l’absence d’organisation et la propagation des erreurs et annulations pour une permission valide.

Depuis la racine du dépôt, exécuter :

```powershell
dotnet run --project .\tests\Carreer_manager.RepositoryTests\Carreer_manager.RepositoryTests.csproj
```

Le code de la fondation reste indépendant de l’interface graphique et de SQLite. Il n’ajoute aucun package NuGet, compte, mécanisme de connexion, session persistée ou migration.
