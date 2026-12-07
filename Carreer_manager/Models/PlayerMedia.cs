namespace Carreer_manager.Models;

public enum PlayerMediaType
{
    Photo = 0,
    Video = 1
}

/// <summary>Référence à un fichier externe; aucun contenu binaire n'est stocké dans SQLite.</summary>
public sealed class PlayerMedia
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public PlayerMediaType MediaType { get; set; }
    public string? Description { get; set; }
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed record PlayerMediaEntry(PlayerMedia Media, string ResolvedPath, bool FileExists);
