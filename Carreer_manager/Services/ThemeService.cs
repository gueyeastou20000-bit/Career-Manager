using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using Windows.UI.ViewManagement;

namespace Carreer_manager.Services.Settings;

public sealed class ThemeService
{
    // Palette sombre (valeurs d'origine de Colors.xaml)
    private static readonly Dictionary<string, Color> DarkPalette = new()
    {
        ["CM.BackgroundBrush"] = C("#080B09"),
        ["CM.SurfaceBrush"] = C("#111713"),
        ["CM.CardBrush"] = C("#1A211D"),
        ["CM.CardHoverBrush"] = C("#222D26"),
        ["CM.BorderBrush"] = C("#303B34"),
        ["CM.BorderLightBrush"] = C("#3B4940"),
        ["CM.TextPrimaryBrush"] = C("#F3F7F4"),
        ["CM.TextSecondaryBrush"] = C("#A5B0A8"),
        ["CM.TextDisabledBrush"] = C("#657169"),
        ["CM.SuccessBrush"] = C("#16C75A"),
        ["CM.WarningBrush"] = C("#F5B942"),
        ["CM.DangerBrush"] = C("#F05252"),
        ["CM.InfoBrush"] = C("#55A7F7"),
    };

    // Palette claire
    private static readonly Dictionary<string, Color> LightPalette = new()
    {
        ["CM.BackgroundBrush"] = C("#F4F7F5"),
        ["CM.SurfaceBrush"] = C("#EAF0EC"),
        ["CM.CardBrush"] = C("#FFFFFF"),
        ["CM.CardHoverBrush"] = C("#E8F0EA"),
        ["CM.BorderBrush"] = C("#D3DCD6"),
        ["CM.BorderLightBrush"] = C("#E3EAE5"),
        ["CM.TextPrimaryBrush"] = C("#111713"),
        ["CM.TextSecondaryBrush"] = C("#4E5B53"),
        ["CM.TextDisabledBrush"] = C("#8A968E"),
        ["CM.SuccessBrush"] = C("#0E9F47"),
        ["CM.WarningBrush"] = C("#B7791F"),
        ["CM.DangerBrush"] = C("#D13438"),
        ["CM.InfoBrush"] = C("#1F78D1"),
    };

    // Couleurs d'accentuation : principale, claire, foncée
    private static readonly Dictionary<string, (Color Main, Color Light, Color Dark)> Accents = new()
    {
        ["Green"] = (C("#16C75A"), C("#65F58B"), C("#0D7136")),
        ["Blue"] = (C("#2F80ED"), C("#7DB2FF"), C("#1B4F9C")),
        ["Orange"] = (C("#F2994A"), C("#FFC08A"), C("#A8571A")),
        ["Red"] = (C("#EB5757"), C("#FF9B9B"), C("#9B2C2C")),
        ["Purple"] = (C("#9B51E0"), C("#C79BF5"), C("#5E2B97")),
    };

    /// <summary>Applique thème et accent. root = contenu de la fenêtre.</summary>
    public void Apply(UserSettings settings, FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(root);

        bool dark = ResolveIsDark(settings.Theme);

        root.RequestedTheme = dark ? ElementTheme.Dark : ElementTheme.Light;

        foreach (var (key, color) in dark ? DarkPalette : LightPalette)
            SetBrush(key, color);

        ApplyAccent(settings.AccentColor);
    }

    private static void ApplyAccent(string accentName)
    {
        if (!Accents.TryGetValue(accentName, out var accent))
            accent = Accents["Green"];

        // Les pinceaux « verts » de la marque servent de couleur d'accentuation.
        SetBrush("CM.MoneyGreenBrush", accent.Main);
        SetBrush("CM.LightGreenBrush", accent.Light);
        SetBrush("CM.DarkGreenBrush", accent.Dark);
    }

    private static bool ResolveIsDark(AppTheme theme)
    {
        switch (theme)
        {
            case AppTheme.Dark: return true;
            case AppTheme.Light: return false;
            default:
                // Système : on regarde la couleur de fond de Windows
                var background = new UISettings().GetColorValue(UIColorType.Background);
                return background.R < 128;
        }
    }

    private static void SetBrush(string key, Color color)
    {
        if (FindBrush(Application.Current.Resources, key) is SolidColorBrush brush)
            brush.Color = color;
    }

    private static object? FindBrush(ResourceDictionary dictionary, string key)
    {
        if (dictionary.TryGetValue(key, out var value))
            return value;

        foreach (var merged in dictionary.MergedDictionaries)
        {
            var found = FindBrush(merged, key);
            if (found != null) return found;
        }

        return null;
    }

    private static Color C(string hex)
    {
        hex = hex.TrimStart('#');
        return Color.FromArgb(
            255,
            Convert.ToByte(hex.Substring(0, 2), 16),
            Convert.ToByte(hex.Substring(2, 2), 16),
            Convert.ToByte(hex.Substring(4, 2), 16));
    }
}