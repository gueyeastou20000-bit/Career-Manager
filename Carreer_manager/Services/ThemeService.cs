using Carreer_manager.Enums;
using Carreer_manager.Models;
using Microsoft.UI.Xaml;

namespace Carreer_manager.Services.Settings;

public sealed class ThemeService
{
    /// <summary>Applique le thème des paramètres à la racine de la fenêtre.</summary>
    public void Apply(UserSettings settings, FrameworkElement root)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(root);

        root.RequestedTheme = settings.Theme switch
        {
            AppTheme.Light => ElementTheme.Light,
            AppTheme.Dark => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
    }
}