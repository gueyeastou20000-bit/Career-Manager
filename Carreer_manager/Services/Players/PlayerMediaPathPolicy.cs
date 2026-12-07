using Carreer_manager.Models;

namespace Carreer_manager.Services.Players;

/// <summary>Résout des références média sans déplacer ou copier les fichiers.</summary>
public sealed class PlayerMediaPathPolicy
{
    private static readonly HashSet<string> PhotoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg" };
    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".wmv" };

    private readonly string _root;

    public PlayerMediaPathPolicy(string? mediaRoot = null)
    {
        string root = string.IsNullOrWhiteSpace(mediaRoot)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Carreer_manager", "Media")
            : mediaRoot;
        _root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
    }

    public string StoreExistingPath(string suppliedPath, PlayerMediaType mediaType)
    {
        if (string.IsNullOrWhiteSpace(suppliedPath))
            throw new ArgumentException("Le chemin du fichier est obligatoire.", nameof(suppliedPath));
        string trimmed = suppliedPath.Trim();
        bool rooted = Path.IsPathRooted(trimmed);
        string fullPath = Path.GetFullPath(rooted ? trimmed : Path.Combine(_root, trimmed));
        if (!rooted && !IsUnderRoot(fullPath))
            throw new UnauthorizedAccessException("Un chemin relatif ne peut pas sortir du dossier média configuré.");
        ValidateExtension(fullPath, mediaType);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException("Le fichier média indiqué n'existe pas.", fullPath);
        return IsUnderRoot(fullPath) ? Path.GetRelativePath(_root, fullPath) : fullPath;
    }

    public string ResolveStoredPath(string storedPath, PlayerMediaType mediaType)
    {
        if (string.IsNullOrWhiteSpace(storedPath))
            throw new InvalidDataException("La référence média enregistrée est vide.");
        bool rooted = Path.IsPathRooted(storedPath);
        string fullPath = Path.GetFullPath(rooted ? storedPath : Path.Combine(_root, storedPath));
        if (!rooted && !IsUnderRoot(fullPath))
            throw new UnauthorizedAccessException("La référence relative sort du dossier média configuré.");
        ValidateExtension(fullPath, mediaType);
        return fullPath;
    }

    private bool IsUnderRoot(string fullPath)
    {
        string prefix = _root + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static void ValidateExtension(string path, PlayerMediaType mediaType)
    {
        HashSet<string> allowed = mediaType switch
        {
            PlayerMediaType.Photo => PhotoExtensions,
            PlayerMediaType.Video => VideoExtensions,
            _ => throw new ArgumentOutOfRangeException(nameof(mediaType))
        };
        if (!allowed.Contains(Path.GetExtension(path)))
            throw new ArgumentException("L'extension du fichier ne correspond pas à un format média autorisé.", nameof(path));
    }
}
