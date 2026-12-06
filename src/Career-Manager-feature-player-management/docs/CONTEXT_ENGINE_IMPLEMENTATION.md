# Fondations du Context Engine

**État :** contrats et pipeline de fondation implémentés ; aucune récupération réelle ni intégration d’assistant. Cette livraison ne constitue ni une preuve d’isolation de données, ni un service prêt à transmettre des données à un modèle.

`NoData` distingue maintenant `no_data` (le provider ne retourne aucun élément) de `no_usable_data` (des éléments existent, mais la politique n’en conserve aucun).

## Résultat à sept états

`AiContextStatus` définit `Success`, `NoData`, `Denied`, `InvalidRequest`, `Unavailable`, `Cancelled` et `Error`. Seul `Success` transporte des sections non vides. Les autres états ont toujours une liste de sections vide. Chaque résultat porte un code de raison stable, limité et non descriptif, ainsi qu’un identifiant de corrélation facultatif. Aucun message d’exception ou détail de diagnostic n’est inclus dans le résultat.

Les exceptions d’annulation observées lorsque le jeton fourni est annulé deviennent `Cancelled`. Une indisponibilité technique signalée par `AiContextDependencyUnavailableException` devient `Unavailable`. Les exceptions inattendues sont converties en `Error` avec un code générique. Le moteur n’expose ni exception brute ni trace d’appel. Il ne journalise pas ces valeurs.

## Contrats

Les types vivent dans `Carreer_manager.Services.AI.Context` et restent indépendants de SQLite et WinUI :

- `IAiContextEngine.BuildAsync` orchestre une requête avec un jeton d’annulation.
- `IAiContextDataProvider` n’expose aucune méthode globale `GetAll`; son opération est ciblée et reçoit l’identité de confiance ainsi que la requête.
- `IAiContextResourceAuthorizer` sépare le contrôle du périmètre de l’autorisation de capacité, reçoit la liste complète des `ResourceIds` et distingue `Allowed`, `Denied` et `Unverifiable`. Une décision `Allowed` signifie que le descripteur et chacun des identifiants transmis ont été vérifiés. Le moteur fige la liste en snapshot immuable avant validation et réutilise ce même snapshot pour le contrôle et la récupération.
- `AiContextRequest` ne contient pas de rôle utilisateur; l’identité provient de `ICurrentIdentityProvider`.
- `AiContextSection` et `AiContextSource` portent classification et provenance internes, lesquelles ne sont pas destinées à être sérialisées vers un modèle.
- `AiContextPolicy` applique une allowlist de champs, des exclusions prioritaires, une allowlist de sensibilités, `MaxFieldsPerSection` (strictement positif, valeur par défaut 32) et les limites d’éléments/caractères. Les collections publiques sont des instantanés en lecture seule.

Le moteur utilise le snapshot d’identité de confiance qu’il a obtenu pour l’évaluation via `AiAuthorizationService.AuthorizeIdentity`, puis le même snapshot pour le contrôle de ressource et le provider. L’autorisation existante demeure une décision de capacité par rôle et ne prouve pas la propriété d’une ressource.

## Ordre et décisions fail-closed

1. Vérifier la forme de la demande, la permission, les GUID, la ressource explicite et la taille du texte.
2. Obtenir une identité depuis `ICurrentIdentityProvider`; refuser si absente, non authentifiée, désactivée ou invalide.
3. Évaluer la permission sur le snapshot de cette identité.
4. Vérifier le périmètre du descripteur et de chaque `ResourceId` avant la lecture. Un refus donne `Denied`; un périmètre impossible à vérifier donne `Unavailable`. Aucun identifiant non vérifié n’est transmis au provider.
5. Appeler uniquement le contrat ciblé de données.
6. Contrôler classification et champs, appliquer l’allowlist/exclusions et les limites, puis fabriquer un résultat minimisé.

Une organisation absente (`OrganizationId == null`) ne signifie jamais accès global. Les tests fournissent explicitement une décision `Unverifiable` pour ce cas. Aucun fallback à une lecture globale n’existe dans le moteur.

## Minimisation et traitement des entrées

La politique par instance doit définir ses champs et sensibilités autorisés. Les champs exclus par défaut incluent notamment les identifiants internes, courriels, noms complets, dates de naissance et chemins de photo/logo. Le moteur vérifie le nombre de champs avant la création du dictionnaire, qui ne peut contenir plus de `MaxFieldsPerSection` entrées. Le coût en caractères est calculé d’abord dans une variable locale à la section; le coût global ne progresse qu’après acceptation de la section. Chaque insertion candidate est vérifiée avant d’ajouter le champ. En mode `DropInvalidSectionOrField`, une section qui dépasse le budget restant est abandonnée sans consommer de budget; les champs au-delà du plafond par section ne sont pas traités. En mode strict, un dépassement produit un résultat contrôlé. Les catégories et notes/références restent des données non fiables et ne deviennent jamais des paramètres d’autorisation. Le texte de requête ne modifie ni rôle, ni filtres, ni outils.

## Tests ajoutés — non exécutés

`AiContextEngineTestSuite` utilise des fournisseurs et contrôleurs simulés. Elle vérifie plus de vingt scénarios, notamment `CorrelationId` vide normalisé sans exception, mutation de la liste source pendant le contrôle sans changement du snapshot, refus de `ResourceIds` hors périmètre ou invérifiables, liste mixte refusée, refus par un contrôleur simulé d’un descripteur vide, budget abandonné non consommé, cumul exact entre sections, limite de champs en modes strict et drop, dépassement contrôlé avant résultat, les deux codes `NoData`, erreurs et annulations.

Aucun test ni build n’a été exécuté conformément au mandat. Les scénarios ne valident que la logique de contrats simulée; ils ne prouvent pas le comportement d’un adaptateur de stockage réel.

## Limites et bloqueurs

- Aucun provider de données concret n’est créé et aucune donnée SQLite n’est lue.
- Aucun contrôle de propriété organisationnelle/club/joueur n’est implémenté. La capacité existante ne constitue pas une isolation par ressource.
- Le contrat exige un contrôle individuel exhaustif de chaque identifiant, mais aucun implémenteur réel de `IAiContextResourceAuthorizer` ni provider concret n’est livré ici. Le test du descripteur vide vérifie seulement le comportement du contrôleur simulé conforme; le moteur seul ne garantit pas l’isolation des ressources. Les garanties au-delà des doubles de test restent à implémenter avant toute donnée réelle.
- Aucun assistant n’est raccordé à ce moteur; aucun AI Orchestrator, appel OpenRouter, secret, prompt modèle ou accès réseau n’est ajouté.
- Aucun chemin d’écriture n’est fourni au moteur. Toute action de mutation nécessiterait une autorisation distincte et une validation humaine.
- Avant une intégration réelle, définir et implémenter les relations de propriété, les règles de visibilité/publication, les requêtes ciblées scoping, la gestion des données confidentielles et la traçabilité exigée. Faire examiner l’intégration par le Membre 5 avant de poursuivre.

## Vérification proposée pour le Membre 5

Après autorisation, commandes PowerShell suggérées depuis la racine du dépôt (non exécutées ici) :

```powershell
git diff --check
git status -sb
dotnet run --project .\tests\Carreer_manager.RepositoryTests\Carreer_manager.RepositoryTests.csproj
```
