# Comptes locaux de démonstration

Cet outil console séparé crée les huit comptes M3 du tableau de la mission 8.1 dans la base locale par défaut de Career Manager (`%LOCALAPPDATA%\Carreer_manager\career_manager.db`). Il n’est ni référencé par l’application WinUI ni exécuté au démarrage. Il n’accepte l’exécution qu’en configuration `Debug` et qu’avec l’argument explicite `--execute`.

Comptes cibles : `player@career-manager.test` (Player), `scout@career-manager.test` (Scout), `manager@career-manager.test` (Manager), `analyst@career-manager.test` (Analyst), `videoanalyst@career-manager.test` (VideoAnalyst), `datamoderator@career-manager.test` (DataModerator), `admin@career-manager.test` (Admin) et `systemadmin@career-manager.test` (SystemAdmin).

Définissez `CAREER_MANAGER_DEMO_PASSWORD` dans le processus PowerShell avant l’exécution. La politique appliquée est celle d’`AuthService.IsPasswordStrong` : 8 à 128 caractères, au moins une majuscule, une minuscule et un chiffre. Si la variable est absente ou invalide, le seed s’arrête avant l’ouverture et la migration de la base. La valeur du mot de passe et les hashes ne sont jamais affichés.

Commande volontaire :

```powershell
dotnet run --project tools\CareerManager.DemoSeed\CareerManager.DemoSeed.csproj --configuration Debug -- --execute
```

Le seed utilise le même `AuthService`, `IPasswordHasher` BCrypt et `UserRepository` que l’application. Avant toute insertion, il vérifie les huit adresses : pour une adresse déjà présente, il ne change rien que si le nom, le rôle canonique, l’état actif et le mot de passe correspondent exactement au seed; sinon il s’arrête sans écraser ce compte ni créer une partie du lot. Une réexécution avec le même mot de passe ne crée pas de doublons.

Les huit comptes sont créés avec les valeurs du rôle canonique M3. `Analyst` et `Admin` ne sont pas rabattus vers un rôle legacy. Les comptes ne reçoivent ni `OrganizationId`, ni joueur lié, ni association `UserClubs`, ni permission globale. Aucun rôle n’est considéré comme une autorisation globale Players. Il n’existe pas actuellement de permission Players explicite ni de service M3 de clubs raccordé à l’interface; la page Players demeure donc verrouillée.

Les tests du seed sont ajoutés au véritable projet console de tests du dépôt. Ils vérifient les comptes, les rôles M3, les hashes BCrypt, les connexions, l’idempotence, les collisions, les clubs explicites, la variable absente/faible et le verrouillage Players. Le contrôle Players est une régression source du garde fail-closed, pas un test d’intégration UI : aucun fournisseur de scope M3/Players n’est raccordé. Le seed n’est pas lancé automatiquement et ne modifie pas les comptes déjà créés par l’inscription publique.
