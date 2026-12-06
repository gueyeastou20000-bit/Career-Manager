# Notes d’implémentation AI Provider

- État de transfert : fichiers OpenRouter copiés sans commit depuis `.integration-member1-ui` vers le dossier source sur `feature/player-management`. Préserver le changement local `Carreer_manager/Pages/HomePage.xaml`; supprimer le worktree d’intégration seulement après vérification du transfert.
- Mission : fondation IA OpenRouter seulement, aucun accès repository/SQLite, aucune logique Scout/Admin ni modification UI. Pas de commit, push ou merge.
- IDs vérifiés dans les sources officielles consultées le 2026-12-06 : alias `~google/gemini-pro-latest` et modèle `google/gemma-4-31b-it`. L’alias Gemini suit une cible mutable; prix également dépendant de cette cible. `google/gemini-2.5-flash` apparaissait indisponible à la date d’observation.
- Endpoint officiel : `https://openrouter.ai/api/v1/chat/completions`, POST, authentification Bearer, corps JSON `model` + `messages`. Les erreurs peuvent être présentes dans un HTTP 200; ne pas exposer le texte brut du fournisseur.
- Références : https://openrouter.ai/google ; https://openrouter.ai/~google/gemini-pro-latest/llms.txt ; https://openrouter.ai/google/gemma-4-31b-it/llms.txt ; https://openrouter.ai/docs/api-reference/chat-completion ; https://openrouter.ai/docs/api-reference/errors.
- Validation antérieure de build a rencontré un échec de restauration NuGet/TLS vers `api.nuget.org`; toute réussite de build/test doit être basée sur une nouvelle exécution observable.
- Le test harness console cible .NET 10; les liens compilent uniquement `Services/AI/Abstractions`, `Configuration`, `Models` et `Providers`, et la suite AI est appelée via le `Check(string, Action)` existant.
