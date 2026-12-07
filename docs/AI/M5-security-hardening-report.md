

## Mise à jour après la mission de correction des huit échecs

- Le fallback `FailClosedAdminResourceAuthorizer` utilise désormais `M3CanonicalRole` et ne dépend plus de `UserRole` comme source d’autorité. Il reste strictement fermé : `Denied` pour une identité ou une requête invalide, `CannotVerify` pour une requête autrement valide mais invérifiable, jamais `Allow`.
- Les fixtures `BackOfficeAdminTestSuite` utilisent un identifiant de demandeur stable et identique à l’identité de confiance pour les scénarios valides. Les scénarios de falsification conservent leurs identifiants distincts et leurs assertions de refus.
- La création des tickets reste postérieure à l’analyse et à l’orchestration.
- La vérification `RequesterId`, l’absence d’appel LLM après refus/indisponibilité et le workflow `PendingReview` restent inchangés.

La validation par `dotnet run` et `dotnet build` reste impossible sur ce poste tant que `Microsoft.Data.Sqlite.Core 11.0.0` n’est pas disponible. La tentative de restauration a échoué sur `NU1301` lors de la connexion TLS/authentification à `https://api.nuget.org/v3/index.json`. Aucun fichier de dépendance n’a été modifié.


## Mise à jour — finalisation des trois scénarios M3 restants

Les trois résultats `Unavailable`/`Denied` provenaient des fixtures, et non d'un assouplissement nécessaire de l'autorisation de production : `M3AdminResourceAuthorizer` exige désormais la résolution concrète des ressources ciblées par `IAdminResourceScopeResolver`. Les requêtes d'organisation et de club ne fournissaient auparavant aucun `TargetResourceIds`, donc aucun périmètre réel ne pouvait être vérifié.

La fixture M3 utilise maintenant un registre de ressources déterministe réservé aux tests. `RequestWithOrg` enregistre une ressource avec `OrganizationId` et lui associe son identifiant concret ; `RequestWithClub` enregistre une ressource avec l'organisation et le club correspondants. `M3Fixture` injecte ce resolver de test, tandis que les vérifications `IClubOrganizationVerifier` restent obligatoires pour les clubs. Les cas d'une autre organisation, d'un club non rattaché, d'une confusion `OrganizationId`/`ClubId` ou d'une relation invérifiable restent respectivement refusés ou indisponibles avant tout accès aux données et tout appel LLM.

Le scénario global conserve les deux conditions exigées par la production : `HasGlobalScope` et la permission explicite `M3AdminPermissions.ProposedGlobalAuditScope` (`audit.global`), avec résolution concrète des ressources. Cette permission est explicitement marquée « proposée » dans le contrat M3 et n'est pas fabriquée par la fixture : tant que M3 ne l'émet pas réellement, l'accès global d'un `DataModerator` doit rester fermé. Aucun accès global n'est accordé sur `HasGlobalScope` seul.

### Validation

- `git diff --check` : réussi.
- Exécution `dotnet run --project tests\Carreer_manager.RepositoryTests\Carreer_manager.RepositoryTests.csproj` : non exécutée dans cette reprise, conformément au blocage NuGet déjà constaté (`NU1301`, accès interdit à `api.nuget.org:443`, dépendance `Microsoft.Data.Sqlite.Core 11.0.0` indisponible localement).
- `dotnet build Carreer_manager.slnx` : non exécuté pour la même raison.
- La cible finale attendue reste 142/142 ; elle devra être confirmée par le build et les tests sur un environnement disposant des paquets NuGet.
- Aucun commit, push, merge, restauration de fichiers, migration SQLite ou modification de dépendance n'a été effectué.

Un audit humain reste requis avant toute intégration.
