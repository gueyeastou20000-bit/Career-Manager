# Rapport — Sécurisation du seed Premier League

## Corrections réalisées

Le seed utilise maintenant une transaction SQLite unique, portée par une seule connexion. Les recherches et les insertions concernant ligue, compétition, clubs, associations et joueurs reçoivent toutes cette même transaction. La transaction est validée à la fin; toute exception provoque un rollback explicite, et une erreur de rollback est rapportée avec l’erreur de seed. Microsoft documente qu’une transaction regroupe les commandes en une seule unité atomique et restaure l’état antérieur après rollback [1].

Les dépôts restent utilisables normalement hors seed. Le nouveau `SqliteConnectionScope` emprunte la connexion transactionnelle sans la libérer; pour les appels ordinaires, il ouvre et possède sa propre connexion. Les recherches d’idempotence s’effectuent elles aussi dans la transaction.

Seules les lignes manquantes sont insérées. Les joueurs et clubs existants ne sont pas mis à jour ni réaffectés; les noms ambigus arrêtent le processus; les associations utilisent `INSERT OR IGNORE`. Le runner n’accède pas à la table des utilisateurs. Un test utilise un compte synthétique `elcholo@test.invalid` dans une base temporaire pour vérifier sa conservation. Le compte réel et la base locale n’ont pas été ouverts ou modifiés. Le seed de production n’a pas été lancé.

## Dates de naissance inconnues

`Player.BirthDate` est un `DateOnly` non nullable. Le schéma existant définit `Players.BirthDate TEXT NOT NULL`, sans contrainte de format ou de plage supplémentaire. Le dépôt sérialise les dates en `yyyy-MM-dd` et les relit avec `DateOnly.ParseExact`. `DateOnly.MinValue` s’écrit `0001-01-01` et est relisible par le code existant. Cette valeur est documentée dans le modèle et le dépôt comme sentinelle « inconnue », non comme date de naissance affirmée. Le seed ne fabrique aucune date et le schéma n’a pas été modifié. Un scénario de test ajouté vérifie la valeur modèle et la valeur stockée; il n’a pas encore été exécuté.

## Ressources et chemins

Les huit portraits requis sont vérifiés avant l’ouverture de la transaction. Le seed stocke des chemins relatifs (`Media/Players/Photos/...`). Un scénario de test vérifie qu’ils ne sont pas absolus et que les fichiers correspondants existent; ce test n’a pas été exécuté. Les trois SVG `UnknownPlayer.svg`, `UnknownClub.svg` et `UnknownLeague.svg` sont présents et déclarés comme ressources applicatives. Le résolveur fournit un fallback pour chaque type; joueur et club sont raccordés aux contrôles existants. Aucun écran de ligue n’utilise actuellement le fallback `League`. Les branchements WinUI et l’événement de chargement d’image n’ont pas été validés en exécution.

La page officielle Premier League liste les clubs 2026/27 [2]. Les conditions du portail officiel des logos ne donnent pas une autorisation claire pour leur redistribution dans cette application de démonstration [3]; aucun logo officiel n’est intégré.

## Fichiers modifiés pour cette mission

- `Carreer_manager/Models/Player.cs` et `Carreer_manager/Data/Repositories/SQLite/SqlitePlayerRepository.cs` : documentation du sentinel `DateOnly.MinValue`; sérialisation inchangée.
- `Carreer_manager/Data/Repositories/Contracts/ILeagueRepository.cs`, `IClubRepository.cs`, `ICompetitionRepository.cs`, `IPlayerRepository.cs` : paramètres transactionnels optionnels pour les opérations nécessaires au seed.
- `Carreer_manager/Data/Repositories/SQLite/SqliteConnectionScope.cs` : nouveau scope de connexion empruntée ou possédée.
- `Carreer_manager/Data/Repositories/SQLite/SqliteLeagueRepository.cs`, `SqliteClubRepository.cs`, `SqliteCompetitionRepository.cs` et `SqlitePlayerRepository.cs` : enlistment transactionnel des recherches/insertions utilisées par le seed.
- `tools/CareerManager.DemoSeed/PremierLeagueDemoSeedRunner.cs` : transaction globale, commit/rollback explicite, date inconnue explicite.
- `tools/CareerManager.DemoSeed/PremierLeagueSeedCommand.cs` et `CareerManager.DemoSeed.csproj` : injection de la factory et lien du scope SQLite.
- `tests/Carreer_manager.RepositoryTests/PremierLeagueDemoSeedTestSuite.cs` : tests ajoutés pour échec tardif et rollback, relance, conservation d’un compte de test et de champs existants, date inconnue, chemins relatifs, 20 associations et portraits.
- `docs/AUDIT-MISSION-CAREER-MANAGER.md` : présent rapport.

Au cours du complément de mission, aucun écran ni navigation canonique M3 n’a été refactoré. `launchSettings.json`, `.manus/`, les sauvegardes d’origine et la base réelle n’ont pas été modifiés. Aucun commit ou push n’a été effectué.

## Validation et limites

**Suite automatisée exécutée : 240 réussites, 0 échec**, code retour 0, via le harness `tests\Carreer_manager.RepositoryTests`. Elle comprend notamment les suites du seed Premier League : rollback après erreur tardive, idempotence, conservation des joueurs/clubs et non-modification d’`elcholo`. Les tests utilisent leurs propres bases temporaires; ils ne valident pas le parcours UI.

Contrôles statiques exécutés et réussis : XML des trois projets lisible; XML des trois SVG lisible; portraits requis présents (8/8); aucune chaîne de chemin absolu propre à cette machine trouvée dans le code balayé. Ces contrôles ne remplacent pas la compilation ni l’exécution des tests.

Le build WinUI explicite a réussi avec `dotnet build --no-restore .\Carreer_manager\Carreer_manager.csproj` : code retour 0, `Build succeeded`, 0 erreur, 1 avertissement `CS0108` sur `PerformanceHistoryPage.Style(string)` qui masque `FrameworkElement.Style` (ligne 242). Cible produite : `net10.0-windows10.0.26100.0\win-x64`. Le build compile le projet, mais l’application n’a pas été lancée pour valider les écrans.

### Complément — base de démonstration Manager

Le chemin exact fourni par l’utilisateur existe : `C:\Users\GOLD COMPUTERS\AppData\Local\Packages\ff5c2770-73bb-401c-991b-a1ec4d5e6434_ycbtsaevs229r\LocalCache\Local\Carreer_manager\career_manager.db` (266 240 octets; dernière écriture observée à 05:09:53). Deux sauvegardes voisines ont été relevées et laissées intactes : `career_manager.db.backup_20261207_023700` (253 952 octets) et `career_manager.db.backup_before_elcholo_activation` (266 240 octets).

Une copie isolée a été créée à `demo-data\career_manager_demo_20261207.db` avant toute opération de seed; sa taille (266 240 octets) et son SHA-256 (`bf5654b3848befa65e73395945bddabfd2ddd88573f2f1519f450115956f666d`) correspondent à la source au moment de la copie. La source n’a pas été ouverte par SQLite ni modifiée. La copie contient l’ensemble des données de la base source; elle est privée, doit rester locale et ne doit pas être partagée ni commitée. Le dossier `demo-data/` est exclu localement via `.git/info/exclude` pour éviter son ajout accidentel. L’audit en lecture seule de la copie trouve `elcholo` actif, rôle M3 Manager (`M3Role=2`, rôle legacy `2`), mais **0 association `UserClubs`**; la copie contient alors 0 ligue Premier League, 0 compétition 2026/2027, 0 club et 0 joueur. Cela explique le périmètre vide : `PlayerAccessService` refuse au Manager la lecture s’il n’a aucun club affecté.

Le runner Premier League a été invoqué avec le seul chemin de copie, mais son build s’est arrêté avant l’exécution avec `NU1301` (index `https://api.nuget.org/v3/index.json`, échec SSL/absence d’identifiants). Aucun seed ni aucune association n’a été écrite. L’audit après arrêt confirme que les compteurs de la copie sont toujours à zéro et qu’`elcholo` conserve son rôle, son statut et l’absence d’association. Le parcours UI Manager et Manager AI sur cette copie ne sont donc pas prêts à être présentés.

Dans ce complément, aucune page Joueurs, Matchs ou Accueil, ni l’assistant Manager AI n’a été modifiée ou validée en exécution; aucun match, événement ou performance n’a été injecté. Le parcours de démonstration complet reste à réaliser et à vérifier.

### Critères attendus pour une compilation réussie

Pour le build WinUI : code retour 0, ligne `Build succeeded`, `0 Error(s)` et génération de l’assembly sous `Carreer_manager\bin\Debug\net10.0-windows10.0.26100.0\win-x64\Carreer_manager.dll`. Ces critères ont été remplis; l’avertissement `CS0108` ci-dessus reste à examiner séparément. Pour la suite automatisée, le critère est code retour 0 et résumé `240 réussi(s), 0 échec(s)`; ce critère est également rempli. Pour le seed, un build réussi ne suffit pas : le journal doit confirmer explicitement le seed et ses compteurs sur `demo-data\career_manager_demo_20261207.db`, puis un audit doit confirmer les 8 joueurs, les clubs/ligue/compétition, les 20 liens club-compétition et l’association limitée attendue pour `elcholo`. Cette vérification n’a pas été atteinte à cause de `NU1301`; ne pas considérer la copie comme prête pour la démonstration.

Fichiers et résultats de ce complément : scripts de contrôle/copie/test/build/seed sous `tools\CareerManager.DemoSeed\`; copie et journaux sous `demo-data\`. Aucun fichier source de l’application ni la navigation M3 n’a été modifié dans ce complément.

## Références

[1]: https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/transactions "Microsoft.Data.Sqlite transactions"
[2]: https://www.premierleague.com/en/clubs "Premier League clubs for the 2026/27 season"
[3]: https://logo.premierleague.com/ "Premier League Logo Site Terms and Conditions"
