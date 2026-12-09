# Career Manager

Application de gestion et d'analyse de carrières de joueurs de football, développée en C# avec WinUI 3 et .NET 10.

## Présentation

Career Manager vise à centraliser les informations relatives aux joueurs, aux rapports de scouting, aux performances et aux opérations de gestion.

Le projet repose sur une architecture organisée en plusieurs responsabilités métier, avec une base de données SQLite et une fondation d'intelligence artificielle destinée à enrichir progressivement les fonctionnalités de l'application.

## Technologies

- C#
- .NET 10
- WinUI 3
- SQLite
- Microsoft.Data.Sqlite
- OpenRouter API (fondation IA)

## Architecture fonctionnelle

Le projet est organisé autour de plusieurs domaines :

- **Gestion des joueurs** : profils et informations des joueurs.
- **Scouting** : rapports d'évaluation technique, tactique, physique et mentale.
- **Gestion et analyse** : données et fonctionnalités liées aux activités footballistiques.
- **Audit** : tickets de contrôle et traçabilité des opérations sensibles.
- **Intelligence artificielle** : fondation d'intégration de modèles IA via OpenRouter.

## Fondation IA — OpenRouter

Une première couche de communication avec les modèles d'intelligence artificielle a été mise en place.

Elle permet de communiquer avec différents modèles à travers une interface commune `IAiProvider`.

### Modèles configurés

- Gemini : `~google/gemini-pro-latest`
- Gemma 4 31B : `google/gemma-4-31b-it`

Les identifiants sont configurables et peuvent être remplacés par des variables d'environnement.

### Configuration

**Installation de la clé (une fois par PC)**, au choix :

- Paramètres > Intelligence artificielle : coller la clé, choisir le modèle (Claude, GPT, Gemini, Mistral…) et cliquer sur « Tester ».
- `powershell -ExecutionPolicy Bypass -File tools\Set-AiKey.ps1` (saisie masquée).
- Déposer la clé dans un fichier `.ai-key` à la racine du dépôt (ignoré par git) : la compilation l'installe automatiquement.

La clé est chiffrée avec DPAPI pour le compte Windows courant dans `%LOCALAPPDATA%\CareerManageri-settings.json`. Elle n'est jamais versionnée : une clé publiée sur GitHub est détectée et révoquée automatiquement. La variable d'environnement `OPENROUTER_API_KEY` reste prioritaire si elle est définie.

Les analyses IA sont regroupées dans le **Centre d'analyse IA** (assistant en langage naturel, rapport de scouting, comparaison de joueurs, avant/après match, compétition, recrutement), accessible aux comptes du staff.

Exemple PowerShell pour la session courante :

```powershell
$env:OPENROUTER_API_KEY = "VOTRE_CLE_OPENROUTER"
```

Variables complémentaires :

| Variable | Description |
|---|---|
| `OPENROUTER_API_KEY` | Clé d'authentification |
| `OPENROUTER_DEFAULT_MODEL` | Modèle par défaut : `Gemini` ou `Gemma4_31B` |
| `OPENROUTER_GEMINI_MODEL_ID` | Identifiant du modèle Gemini |
| `OPENROUTER_GEMMA_MODEL_ID` | Identifiant du modèle Gemma |
| `OPENROUTER_BASE_URL` | Adresse de l'API officielle OpenRouter |
| `OPENROUTER_TIMEOUT_SECONDS` | Délai maximal d'une requête en secondes |

La destination réseau est volontairement limitée à l'hôte officiel `openrouter.ai`, en HTTPS sur le port 443, avec le chemin `/api/v1`.

**Sécurité :** ne jamais inscrire une clé API directement dans le code source, le README, les fichiers de configuration versionnés ou les journaux. Pour un déploiement de production, privilégier un backend sécurisé plutôt que de distribuer une clé partagée dans une application desktop.

### Périmètre actuel

La fondation permet actuellement :
- l'envoi de messages à Gemini ou Gemma ;
- la sérialisation des requêtes ;
- la lecture des réponses ;
- la gestion des erreurs HTTP et des erreurs fournisseur ;
- la gestion des délais d'attente et de l'annulation ;
- la validation de la configuration réseau.

L'intégration aux assistants Scout AI et BackOffice Admin AI, ainsi que l'orchestration et les fonctionnalités métier avancées, restent des étapes distinctes.

Documentation technique complémentaire :
- `docs/AI_PROVIDER.md`
- `docs/AI_PROVIDER_IMPLEMENTATION_NOTES.md`

## Base de données

SQLite, schéma versionné par migrations (`Carreer_manager/Data/Migrations`, version actuelle : **9**). L'application applique les migrations au démarrage et garde une copie `*.avant-vN.bak` de la base avant de la faire évoluer.

La migration 8 (`DataIntegrityMigration`) :
- rattache les matchs à une compétition (`Competitions`, une ligue pour une saison) au lieu de `Leagues` ;
- contrôle par déclencheurs les liens sans clé étrangère (`ScoutingReports.EngagementId/ManagerId`, `Players.SubmittedByUserId`, `PlayerMedia.SubmittedByUserId`, `SubmittedMatches.ReviewedByUserId`, `Users.LinkedPlayerId`) ;
- impose des e-mails uniques sans tenir compte de la casse ;
- ne stocke plus que l'empreinte SHA-256 des jetons de session et purge les sessions expirées ;
- permet de supprimer un joueur dont une note a été révisée.

La migration 9 (`PerformanceIndexMigration`) ajoute l'index `IX_PlayerMatchRatings_SupersedesRatingId` : l'écran d'analyse de compétition passe de 15-25 s à moins de 0,1 s sur la base de démo.

Les médias sont rangés dans un dossier `Media` à côté de la base et référencés par des chemins relatifs. La base de démonstration s'installe toute seule à la première compilation : voir `tools/CareerManager.DemoSeed/README.md`.

## Tests

Les tests du dépôt sont regroupés dans le projet console :

```powershell
dotnet run --project .\tests\Carreer_manager.RepositoryTests\Carreer_manager.RepositoryTests.csproj
```

Compilation de la solution :

```powershell
dotnet build .\Carreer_manager.slnx
```

## État du développement

Le projet est en cours de développement. Les fonctionnalités sont intégrées progressivement selon les responsabilités des membres de l'équipe.

Les fonctionnalités IA documentées ici correspondent à la fondation technique actuellement implémentée et testée, et non à une intégration complète dans l'interface utilisateur.
