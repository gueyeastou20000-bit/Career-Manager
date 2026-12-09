# Installer la base de démonstration

Chaque membre peut préparer localement une base Career Manager complète après avoir cloné ou tiré le dépôt. L’installation est explicite, locale et relançable. Elle applique les migrations SQL du projet puis installe les données de démonstration (ligue, compétition, clubs, joueurs et comptes).

La base par défaut est séparée de la base personnelle de l’application:

```text
%LOCALAPPDATA%\CareerManagerDemo\career_manager_demo.db
```

L’installateur refuse le chemin de la base personnelle (`%LOCALAPPDATA%\Carreer_manager\career_manager.db`) et refuse d’écraser un fichier SQLite existant qui ne porte pas son marqueur de base démo. Avant de mettre à jour une base démo déjà installée, il en crée une sauvegarde SQLite cohérente. Les mots de passe sont hachés avec BCrypt; aucun mot de passe en clair n’est enregistré ni affiché.

## Installation automatique au premier build

À la première compilation **Debug** de `Carreer_manager` (Visual Studio ou `dotnet build`), la cible MSBuild `InstallDemoDatabaseOnFirstBuild` lance `tools\CareerManager.DemoSeed\Install-DemoDatabase.ps1` tant que la base de démonstration n’est pas remplie :

- base absente : elle est installée ;
- base présente mais **sans aucun compte** (par exemple créée vide par l’application) : elle est renommée en `*.vide-<date>.bak`, puis la base complète est installée à sa place ;
- base présente avec des comptes : rien n’est modifié.

Une fois la base prête, le script écrit le fichier témoin `%LOCALAPPDATA%\CareerManagerDemo\.demo-installee` : les compilations suivantes ne relancent plus le script. Supprime ce fichier pour forcer une nouvelle vérification.

- Mot de passe des comptes de démo : `CAREER_MANAGER_DEMO_PASSWORD` s’il est défini, sinon un mot de passe aléatoire est généré une seule fois dans `%LOCALAPPDATA%\CareerManagerDemo\demo-password.txt` (fichier réservé à ton compte Windows, hors du dépôt, jamais affiché).
- Désactiver : `dotnet build -p:SkipDemoDatabaseInstall=true` (ou variable d’environnement `SkipDemoDatabaseInstall=true`).
- Un échec n’arrête pas la compilation : un avertissement s’affiche, et le script peut être relancé à la main :

```powershell
powershell -ExecutionPolicy Bypass -File tools\CareerManager.DemoSeed\Install-DemoDatabase.ps1
```

Avec `-Force`, le script relance l’installation sur une base existante (sauvegarde faite avant). Il faut alors le même mot de passe que lors de la première installation.

Le profil Visual Studio « Carreer_manager (Unpackaged) » pointe sur cette base via `%LOCALAPPDATA%`, ce qui fonctionne sur le PC de chaque membre.

## Installation manuelle

Depuis la racine du dépôt, avec le SDK .NET 10:

```powershell
dotnet run --project tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj -- --init-demo
```

La commande demande un mot de passe en saisie masquée et l’utilise pour les comptes de démonstration. Il doit contenir de 8 à 128 caractères, avec au moins une majuscule, une minuscule et un chiffre. Pour une installation automatisée, définir `CAREER_MANAGER_DEMO_PASSWORD` dans l’environnement du processus avant la commande.

Les comptes installés comprennent `elcholo@gmail.com` (manager), les neuf comptes M3 de démonstration (huit rôles, dont deux Player : `player@career-manager.test`, `player2@career-manager.test`, `scout@career-manager.test`, `manager@career-manager.test`, `analyst@career-manager.test`, `videoanalyst@career-manager.test`, `datamoderator@career-manager.test`, `admin@career-manager.test`, `systemadmin@career-manager.test`), les données Premier League de démonstration et les associations nécessaires aux comptes manager et joueurs. Les deux comptes Player sont liés respectivement à Lucas Bernard et Thomas Moreau; leurs portraits sont chargés depuis `Media/Players/Photos/`. La base contient aussi deux matchs terminés, un match à venir et les performances de deux joueurs; ces enregistrements sont marqués comme données synthétiques de démonstration.

Pour exécuter l’application avec la base installée, utiliser le chemin affiché par l’installateur:

```powershell
$env:CAREER_MANAGER_DB_PATH = "$env:LOCALAPPDATA\CareerManagerDemo\career_manager_demo.db"
```

Puis lancer l’application depuis la même session. Cette variable ne modifie pas le chemin de base par défaut pour les autres sessions.

L’espace Manager fournit une analyse IA de l’effectif et des performances enregistrées du club principal. Pour les requêtes au modèle OpenRouter, définir `OPENROUTER_API_KEY` dans la session avant de lancer l’application. La commande `--smoke-manager-ai` vérifie le parcours de connexion Manager, le périmètre des clubs et une vraie réponse IA; elle exige aussi `CAREER_MANAGER_DEMO_PASSWORD`.

## Vérification et commandes ciblées

```powershell
dotnet run --project tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj -- --verify
dotnet run --project tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj -- --create-elcholo
dotnet run --project tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj -- --smoke-manager-ai
```

`--verify` vérifie le marqueur, les migrations, les tables, les comptes et données attendus, les photos et les clés étrangères. `--create-elcholo` ne fonctionne que sur une base démo marquée et vérifie/crée uniquement ce compte sans modifier ses identifiants existants.

Pour installer ou vérifier un autre fichier explicitement:

```powershell
dotnet run --project tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj -- --init-demo --database "D:\CareerManager\demo.db" --repository-root "$PWD"
dotnet run --project tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj -- --verify --database "D:\CareerManager\demo.db" --repository-root "$PWD"
```

La suppression est volontaire et exige un chemin explicite; une sauvegarde est faite avant suppression:

```powershell
dotnet run --project tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj -- --reset-demo --database "D:\CareerManager\demo.db"
```

`--reset-demo` refuse les bases sans marqueur démo. Les commandes ne sont pas exécutées automatiquement au démarrage de l’application. L’ancien `--execute`, qui ciblait la base personnelle, est désactivé.

## Vérifications développeur

La suite de tests du dépôt couvre l’installation complète, la vérification, l’idempotence et les refus de chemins non sûrs:

```powershell
dotnet run --project tests\Carreer_manager.RepositoryTests\Carreer_manager.RepositoryTests.csproj
```
