using System.Text.Json;
using System.Text.RegularExpressions;

namespace Carreer_manager.Services.Players;

/// <summary>Plateformes vidéo reconnues pour les liens en ligne.</summary>
public enum VideoPlatform
{
    Other,
    YouTube,
    TikTok,
    Instagram,
    Vimeo,
    Dailymotion,
    Facebook,
    X
}

/// <summary>Lien vidéo analysé : plateforme, identifiant, adresse de lecture intégrée et miniature.</summary>
public sealed record VideoLinkInfo(VideoPlatform Platform, string Url, string? VideoId, string? EmbedUrl, string? ThumbnailUrl)
{
    public string PlatformName => Platform switch
    {
        VideoPlatform.YouTube => "YouTube",
        VideoPlatform.TikTok => "TikTok",
        VideoPlatform.Instagram => "Instagram",
        VideoPlatform.Vimeo => "Vimeo",
        VideoPlatform.Dailymotion => "Dailymotion",
        VideoPlatform.Facebook => "Facebook",
        VideoPlatform.X => "X",
        _ => "Lien web"
    };

    /// <summary>Vrai si la vidéo peut être lue dans l'application (lecteur intégré de la plateforme).</summary>
    public bool CanEmbed => EmbedUrl is not null;
}

/// <summary>Métadonnées récupérées en ligne (oEmbed) : titre, auteur, miniature.</summary>
public sealed record VideoLinkMetadata(string? Title, string? Author, string? ThumbnailUrl);

/// <summary>
/// Reconnaît les liens YouTube, TikTok, Instagram, Vimeo, Dailymotion, Facebook et X,
/// et récupère titre/miniature via oEmbed (sans clé d'API).
/// </summary>
public static partial class VideoLinks
{
    public static bool TryParse(string? text, out VideoLinkInfo info)
    {
        info = null!;
        if (string.IsNullOrWhiteSpace(text)) return false;
        string raw = text.Trim().Trim('"');
        if (!raw.Contains("://", StringComparison.Ordinal) && raw.Contains('.') && !raw.Contains('\\'))
            raw = "https://" + raw; // « youtu.be/abc » collé sans https
        if (!Uri.TryCreate(raw, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            return false;
        if (uri.Scheme == Uri.UriSchemeHttp)
            uri = new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = -1 }.Uri;

        string host = uri.Host.ToLowerInvariant();
        if (host.StartsWith("www.", StringComparison.Ordinal)) host = host[4..];
        if (host.StartsWith("m.", StringComparison.Ordinal)) host = host[2..];
        string url = uri.AbsoluteUri;

        if (host is "youtube.com" or "music.youtube.com" or "youtu.be" or "youtube-nocookie.com")
        {
            string? id = host == "youtu.be" ? FirstSegment(uri) : YouTubeId(uri);
            if (id is not null && YouTubeIdPattern().IsMatch(id))
            {
                info = new VideoLinkInfo(VideoPlatform.YouTube, $"https://www.youtube.com/watch?v={id}", id,
                    $"https://www.youtube-nocookie.com/embed/{id}?autoplay=1&rel=0",
                    $"https://i.ytimg.com/vi/{id}/hqdefault.jpg");
                return true;
            }
            info = new VideoLinkInfo(VideoPlatform.YouTube, url, null, null, null);
            return true;
        }

        if (host.EndsWith("tiktok.com", StringComparison.Ordinal))
        {
            Match m = TikTokIdPattern().Match(uri.AbsolutePath);
            string? id = m.Success ? m.Groups[1].Value : null;
            // Les liens courts (vm.tiktok.com/xxxx) sont résolus en ligne par oEmbed ; lecture via le navigateur.
            info = new VideoLinkInfo(VideoPlatform.TikTok, url, id,
                id is null ? null : $"https://www.tiktok.com/embed/v2/{id}", null);
            return true;
        }

        if (host == "vimeo.com" || host == "player.vimeo.com")
        {
            string? id = uri.Segments.Select(s => s.Trim('/')).LastOrDefault(s => s.Length > 0 && s.All(char.IsDigit));
            info = new VideoLinkInfo(VideoPlatform.Vimeo, url, id, id is null ? null : $"https://player.vimeo.com/video/{id}?autoplay=1", null);
            return true;
        }

        if (host is "dailymotion.com" or "dai.ly")
        {
            string? id = host == "dai.ly" ? FirstSegment(uri) : DailymotionIdPattern().Match(uri.AbsolutePath) is { Success: true } d ? d.Groups[1].Value : null;
            info = new VideoLinkInfo(VideoPlatform.Dailymotion, url, id,
                id is null ? null : $"https://www.dailymotion.com/embed/video/{id}?autoplay=1",
                id is null ? null : $"https://www.dailymotion.com/thumbnail/video/{id}");
            return true;
        }

        if (host == "instagram.com")
        {
            Match m = InstagramIdPattern().Match(uri.AbsolutePath);
            string? id = m.Success ? m.Groups[2].Value : null;
            info = new VideoLinkInfo(VideoPlatform.Instagram, url, id, id is null ? null : $"https://www.instagram.com/{(m.Groups[1].Value == "reels" ? "reel" : m.Groups[1].Value)}/{id}/embed", null);
            return true;
        }

        if (host is "facebook.com" or "fb.watch")
        {
            info = new VideoLinkInfo(VideoPlatform.Facebook, url, null,
                $"https://www.facebook.com/plugins/video.php?href={Uri.EscapeDataString(url)}&show_text=false", null);
            return true;
        }

        if (host is "x.com" or "twitter.com")
        {
            info = new VideoLinkInfo(VideoPlatform.X, url, null, null, null);
            return true;
        }

        info = new VideoLinkInfo(VideoPlatform.Other, url, null, null, null);
        return true;
    }

    /// <summary>Adresse oEmbed publique de la plateforme (aucune clé requise), ou null.</summary>
    public static string? GetOEmbedUrl(VideoLinkInfo info) => info.Platform switch
    {
        VideoPlatform.YouTube => $"https://www.youtube.com/oembed?format=json&url={Uri.EscapeDataString(info.Url)}",
        VideoPlatform.TikTok => $"https://www.tiktok.com/oembed?url={Uri.EscapeDataString(info.Url)}",
        VideoPlatform.Vimeo => $"https://vimeo.com/api/oembed.json?url={Uri.EscapeDataString(info.Url)}",
        VideoPlatform.Dailymotion => $"https://www.dailymotion.com/services/oembed?url={Uri.EscapeDataString(info.Url)}",
        _ => null
    };

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private static readonly Dictionary<string, VideoLinkMetadata?> Cache = new(StringComparer.Ordinal);

    /// <summary>Titre, auteur et miniature (null si hors ligne ou plateforme non prise en charge).</summary>
    public static async Task<VideoLinkMetadata?> FetchMetadataAsync(VideoLinkInfo info, CancellationToken ct = default)
    {
        string? endpoint = GetOEmbedUrl(info);
        if (endpoint is null) return info.ThumbnailUrl is null ? null : new VideoLinkMetadata(null, null, info.ThumbnailUrl);
        lock (Cache)
            if (Cache.TryGetValue(info.Url, out VideoLinkMetadata? cached)) return cached;
        VideoLinkMetadata? result = null;
        try
        {
            using HttpResponseMessage response = await Http.GetAsync(endpoint, ct).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                result = ParseOEmbed(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false), info.ThumbnailUrl);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            result = info.ThumbnailUrl is null ? null : new VideoLinkMetadata(null, null, info.ThumbnailUrl);
        }
        lock (Cache) Cache[info.Url] = result;
        return result;
    }

    public static VideoLinkMetadata? ParseOEmbed(string json, string? fallbackThumbnail = null)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            string? Read(string name) => root.TryGetProperty(name, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;
            string? thumb = Read("thumbnail_url");
            if (thumb is not null && !thumb.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) thumb = null;
            return new VideoLinkMetadata(Read("title"), Read("author_name"), thumb ?? fallbackThumbnail);
        }
        catch (JsonException)
        {
            return fallbackThumbnail is null ? null : new VideoLinkMetadata(null, null, fallbackThumbnail);
        }
    }

    private static string? FirstSegment(Uri uri) =>
        uri.Segments.Select(s => s.Trim('/')).FirstOrDefault(s => s.Length > 0);

    private static string? YouTubeId(Uri uri)
    {
        foreach (string part in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            if (part.StartsWith("v=", StringComparison.Ordinal)) return Uri.UnescapeDataString(part[2..]);
        string[] segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length >= 2 && segments[0] is "shorts" or "embed" or "live" or "v") return segments[1];
        return null;
    }

    [GeneratedRegex("^[A-Za-z0-9_-]{11}$")]
    private static partial Regex YouTubeIdPattern();

    [GeneratedRegex(@"/(?:video|v|embed(?:/v2)?|photo)/(\d{8,25})")]
    private static partial Regex TikTokIdPattern();

    [GeneratedRegex(@"/video/([A-Za-z0-9]+)")]
    private static partial Regex DailymotionIdPattern();

    [GeneratedRegex(@"/(p|reel|reels|tv)/([A-Za-z0-9_-]+)")]
    private static partial Regex InstagramIdPattern();
}
