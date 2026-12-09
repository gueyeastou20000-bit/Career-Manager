using System.Text;
using System.Text.Json;
using Carreer_manager.Services.AI.Configuration;

namespace Carreer_manager.Services.AI.Local;

/// <summary>
/// Réglages IA propres à ce PC : clé OpenRouter chiffrée (DPAPI, liée au compte Windows) et modèle choisi.
/// Fichier : %LOCALAPPDATA%\CareerManager\ai-settings.json, jamais versionné.
/// Le script tools/Set-AiKey.ps1 écrit exactement le même format.
/// Priorité de la clé : variable OPENROUTER_API_KEY, puis ce fichier.
/// </summary>
public sealed class AiLocalSettingsStore
{
    // Doit rester identique à l'entropie utilisée par tools/Set-AiKey.ps1.
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("CareerManager.AI.v1");
    private readonly string _path;
    private readonly object _gate = new();
    private Snapshot? _cache;

    public AiLocalSettingsStore(string? path = null)
    {
        _path = path ?? Environment.GetEnvironmentVariable("CAREER_MANAGER_AI_SETTINGS")
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CareerManager", "ai-settings.json");
    }

    public string FilePath => _path;

    public event EventHandler? Changed;

    /// <summary>D'où vient la clé utilisée : "environnement", "fichier local" ou null.</summary>
    public string? KeySource
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OPENROUTER_API_KEY")))
                return "variable d'environnement OPENROUTER_API_KEY";
            return string.IsNullOrWhiteSpace(Load().ApiKey) ? null : "fichier chiffré de ce PC";
        }
    }

    public bool HasApiKey => KeySource is not null;

    public string? GetApiKey()
    {
        string? env = Environment.GetEnvironmentVariable("OPENROUTER_API_KEY");
        return string.IsNullOrWhiteSpace(env) ? Load().ApiKey : env.Trim();
    }

    public string? GetModelId()
    {
        string? env = Environment.GetEnvironmentVariable("CAREER_MANAGER_AI_MODEL");
        if (AiModelCatalog.IsValidModelId(env)) return env!.Trim();
        string? saved = Load().ModelId;
        // Sans choix enregistré : modèle gratuit par défaut.
        return AiModelCatalog.IsValidModelId(saved) ? saved : AiModelCatalog.DefaultModelId;
    }

    /// <summary>Masque la clé pour l'affichage : « sk-or-…a1b2 ».</summary>
    public string? GetMaskedKey()
    {
        string? key = GetApiKey();
        if (string.IsNullOrEmpty(key)) return null;
        return key.Length <= 10 ? "••••" : $"{key[..6]}…{key[^4..]}";
    }

    public void SaveApiKey(string? apiKey)
    {
        string? trimmed = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
        if (trimmed is not null && (trimmed.Length > 512 || trimmed.Any(char.IsWhiteSpace)))
            throw new ArgumentException("La clé ne doit contenir ni espace ni retour à la ligne.", nameof(apiKey));
        Snapshot current = Load();
        Write(current with { ApiKey = trimmed });
    }

    public void SaveModelId(string? modelId)
    {
        string? trimmed = string.IsNullOrWhiteSpace(modelId) ? null : modelId.Trim();
        if (trimmed is not null && !AiModelCatalog.IsValidModelId(trimmed))
            throw new ArgumentException("Identifiant de modèle invalide (format attendu : fournisseur/modele).", nameof(modelId));
        Snapshot current = Load();
        Write(current with { ModelId = trimmed });
    }

    private Snapshot Load()
    {
        lock (_gate)
        {
            if (_cache is not null) return _cache;
            _cache = ReadFromDisk();
            return _cache;
        }
    }

    private Snapshot ReadFromDisk()
    {
        try
        {
            if (!File.Exists(_path)) return Snapshot.Empty;
            FileModel? model = JsonSerializer.Deserialize<FileModel>(File.ReadAllText(_path));
            if (model is null) return Snapshot.Empty;
            string? key = null;
            if (!string.IsNullOrWhiteSpace(model.EncryptedKey))
            {
                byte[] clear = Dpapi.Unprotect(Convert.FromBase64String(model.EncryptedKey), Entropy);
                key = Encoding.UTF8.GetString(clear);
            }
            return new Snapshot(key, model.ModelId);
        }
        catch
        {
            // Fichier illisible ou chiffré pour un autre compte Windows : on fait comme s'il n'y avait rien.
            return Snapshot.Empty;
        }
    }

    private void Write(Snapshot snapshot)
    {
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            string? encrypted = snapshot.ApiKey is null
                ? null
                : Convert.ToBase64String(Dpapi.Protect(Encoding.UTF8.GetBytes(snapshot.ApiKey), Entropy));
            var model = new FileModel { EncryptedKey = encrypted, ModelId = snapshot.ModelId };
            File.WriteAllText(_path, JsonSerializer.Serialize(model, new JsonSerializerOptions { WriteIndented = true }));
            _cache = snapshot;
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private sealed record Snapshot(string? ApiKey, string? ModelId)
    {
        public static Snapshot Empty { get; } = new(null, null);
    }

    private sealed class FileModel
    {
        public string? EncryptedKey { get; set; }
        public string? ModelId { get; set; }
    }
}
