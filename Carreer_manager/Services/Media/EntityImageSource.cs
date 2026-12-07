using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace Carreer_manager.Services.Media;

/// <summary>Resolves local entity imagery and always returns a bundled generic fallback.</summary>
public static class EntityImageSource
{
    public static ImageSource Player(string? path) => Resolve(path, "UnknownPlayer.svg");
    public static ImageSource Club(string? path) => Resolve(path, "UnknownClub.svg");
    public static ImageSource League(string? path) => Resolve(path, "UnknownLeague.svg");

    private static ImageSource Resolve(string? suppliedPath, string fallbackAsset)
    {
        string? found = FindExistingFile(suppliedPath);
        if (found is not null)
            return BitmapSource(found);

        return new SvgImageSource { UriSource = new Uri($"ms-appx:///Assets/{fallbackAsset}") };
    }

    private static string? FindExistingFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        string trimmed = path.Trim();
        if (Path.IsPathRooted(trimmed))
            return File.Exists(trimmed) ? Path.GetFullPath(trimmed) : null;

        string normalized = trimmed.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        foreach (string root in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            string candidate = Path.GetFullPath(Path.Combine(root, normalized));
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static ImageSource BitmapSource(string path) => Path.GetExtension(path).Equals(".svg", StringComparison.OrdinalIgnoreCase)
        ? new SvgImageSource { UriSource = new Uri(path) }
        : new BitmapImage(new Uri(path));
}
