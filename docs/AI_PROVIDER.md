# Fondation AI Provider (OpenRouter)

## Architecture et motivation

`IAiProvider` exprime une conversation générique (`AiChatRequest`, `AiChatMessage`, `AiChatResponse`, `AiModelInfo`) et n’importe pas de notion OpenRouter ou de modèle précis. `OpenRouterAiProvider` est l’adaptateur HTTP : il reçoit un `HttpClient` réutilisable, poste du JSON sur l’endpoint Chat Completions, sélectionne le modèle d’après `OpenRouterOptions` et retourne le texte ainsi que les métadonnées utiles. Le créateur conserve et réutilise le `HttpClient`; le provider ne le recrée pas et ne le détruit pas.

Cette abstraction de bas niveau est distincte de `IAssistantService`, déjà présent pour les assistants applicatifs. Elle ne l’implémente pas et n’ajoute aucune décision Scout/Admin : l’orchestration métier pourra, plus tard, choisir d’appeler un `IAiProvider` sans coupler le contrat de transport à ces responsabilités.

Cette couche n’accède ni aux repositories/SQLite, ni à la logique Scout/Admin, ni aux vues. Aucun SDK ou paquet NuGet n’est ajouté : `HttpClient`, `System.Text.Json` et l’annulation sont fournis par .NET. Il s’agit d’une fondation de transport, pas d’une fonctionnalité utilisateur intégrée à l’interface.

Les réponses HTTP non réussies sont converties en `AiProviderException` typée (authentification, accès, crédits, limite de débit, serveur, réseau, timeout, réponse vide/invalide). Le message brut retourné par le fournisseur et le corps d’erreur ne sont pas recopiés. Les erreurs OpenRouter présentes dans un corps HTTP 200 sont aussi détectées. Aucun log n’est émis par cette couche. L’annulation du jeton appelant reste distincte du timeout configuré. Aucun retry automatique n’est effectué : relancer implicitement une génération pourrait provoquer une seconde requête facturable.

## Modèles et configuration

Valeurs par défaut vérifiées sur le catalogue OpenRouter au moment de l’implémentation :

| Famille | Identifiant OpenRouter par défaut | Sélection |
|---|---|---|
| Gemini Pro latest | `~google/gemini-pro-latest` | `AiModelFamily.Gemini` |
| Gemma 4 31B Instruct | `google/gemma-4-31b-it` | `AiModelFamily.Gemma4_31B` |

L’alias Gemini `~google/gemini-pro-latest` suit le modèle Pro courant. Il n’est donc pas un pin immuable; l’ID résolu et le tarif peuvent changer avec le modèle ciblé. Si une version stable est nécessaire, définir `OPENROUTER_GEMINI_MODEL_ID` à un ID versionné actuellement disponible dans le catalogue OpenRouter. Gemma utilise l’ID exact ci-dessus.

Le démarrage peut créer les objets une seule fois ainsi :

```csharp
var options = OpenRouterOptions.FromEnvironment();
var httpClient = new HttpClient(); // garder/réutiliser pour la durée de vie du service
IAiProvider provider = new OpenRouterAiProvider(httpClient, options);
```

Variables reconnues :

| Variable | Utilité | Valeur par défaut |
|---|---|---|
| `OPENROUTER_API_KEY` | Clé Bearer, lue au moment de chaque appel et absente des options | aucune; appel refusé si absente |
| `OPENROUTER_DEFAULT_MODEL` | `Gemini` ou `Gemma4_31B` (également `gemma` / `gemma4-31b`) | `Gemini` |
| `OPENROUTER_BASE_URL` | Base HTTPS | `https://openrouter.ai/api/v1/` |
| `OPENROUTER_GEMINI_MODEL_ID` | ID configurable du modèle Gemini | `~google/gemini-pro-latest` |
| `OPENROUTER_GEMMA_MODEL_ID` | ID configurable de Gemma | `google/gemma-4-31b-it` |
| `OPENROUTER_TIMEOUT_SECONDS` | Délai strictement positif en secondes | `60` |

Exemple PowerShell local pour saisir la clé sans l’écrire dans la commande ou l’historique du shell :

```powershell
$secureKey = Read-Host 'Clé OpenRouter' -AsSecureString
$env:OPENROUTER_API_KEY = [System.Net.NetworkCredential]::new('', $secureKey).Password
$env:OPENROUTER_DEFAULT_MODEL = 'Gemini' # ou Gemma4_31B
# Lancer l’application depuis ce même processus PowerShell.
```

Cette variable ne dure que dans le processus PowerShell et ses processus enfants. Ne pas ajouter une vraie clé dans les sources, les fichiers de configuration versionnés, l’interface ou les logs.

## Limite desktop et évolutions

Dans une application desktop, une variable d’environnement ne rend pas une clé secrète vis-à-vis de l’utilisateur local ou d’un programme capable d’inspecter le processus. L’approche ci-dessus évite le stockage en dur/versionné et les fuites accidentelles dans l’UI ou les exceptions, mais ne constitue pas un coffre-fort. Pour une distribution multi-utilisateur, l’évolution recommandée est un backend contrôlé qui garde la clé fournisseur côté serveur, applique quotas et authentification, et n’expose à l’application qu’une API métier.

Pour ajouter un modèle d’une famille existante, remplacer son ID via l’option ou sa variable d’environnement. Pour ajouter une nouvelle famille avec sélection explicite, ajouter l’entrée à `AiModelFamily`, l’option/ID associé et les tests de sélection; `IAiProvider` et les modèles de conversation restent inchangés. Un streaming ou un provider direct Google pourrait être ajouté ensuite avec un contrat/adapter approprié. Un SDK direct a été écarté ici pour garder cette première fondation centrée sur l’API OpenRouter et sans dépendance supplémentaire.

## Références officielles

1. [OpenRouter — catalogue Google et modèles](https://openrouter.ai/google)
2. [OpenRouter — alias Gemini Pro latest](https://openrouter.ai/~google/gemini-pro-latest/llms.txt)
3. [OpenRouter — Gemma 4 31B Instruct](https://openrouter.ai/google/gemma-4-31b-it/llms.txt)
4. [OpenRouter — Chat Completions API](https://openrouter.ai/docs/api-reference/chat-completion)
5. [OpenRouter — erreurs API et génération](https://openrouter.ai/docs/api-reference/errors)
