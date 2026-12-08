using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Players;

public sealed class PlayerMediaService
{
    private readonly IPlayerMediaRepository _media;
    private readonly PlayerAccessService _access;
    private readonly PlayerMediaPathPolicy _paths;

    public PlayerMediaService(
        IPlayerMediaRepository media,
        PlayerAccessService access,
        PlayerMediaPathPolicy paths)
    {
        _media = media ?? throw new ArgumentNullException(nameof(media));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _paths = paths ?? throw new ArgumentNullException(nameof(paths));
    }

    public IReadOnlyList<PlayerMediaEntry> GetForPlayer(Guid playerId)
    {
        _ = _access.GetAccessiblePlayer(playerId);
        return _media.GetByPlayerId(playerId)
            .Select(media =>
            {
                if (Uri.TryCreate(media.FilePath, UriKind.Absolute, out Uri? link) && link.Scheme == Uri.UriSchemeHttps)
                    return new PlayerMediaEntry(media, link.AbsoluteUri, true);
                string resolved = _paths.ResolveStoredPath(media.FilePath, media.MediaType);
                return new PlayerMediaEntry(media, resolved, File.Exists(resolved));
            })
            .ToArray();
    }

    public PlayerMediaEntry AddReference(
        Guid playerId,
        string filePath,
        PlayerMediaType mediaType,
        string? description = null)
    {
        _ = _access.RequireManageAccess(playerId);
        string? normalizedDescription = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        if (normalizedDescription?.Length > 500)
            throw new ArgumentOutOfRangeException(nameof(description), "La description ne peut dépasser 500 caractères.");

        // Référence uniquement : aucun File.Copy, File.Move ou contenu binaire SQLite.
        string storedPath = _paths.StoreExistingPath(filePath, mediaType);
        var media = new PlayerMedia
        {
            Id = Guid.NewGuid(),
            PlayerId = playerId,
            FilePath = storedPath,
            MediaType = mediaType,
            Description = normalizedDescription,
            AddedAt = DateTimeOffset.UtcNow
        };
        _media.Add(media);
        string resolved = _paths.ResolveStoredPath(storedPath, mediaType);
        return new PlayerMediaEntry(media, resolved, File.Exists(resolved));
    }

    /// <summary>Retire la référence SQLite; le fichier source reste intact.</summary>
    public bool RemoveReference(Guid mediaId)
    {
        PlayerMedia media = _media.GetById(mediaId) ?? throw new KeyNotFoundException("Référence média introuvable.");
        _ = _access.RequireManageAccess(media.PlayerId);
        return _media.Remove(mediaId);
    }
}
