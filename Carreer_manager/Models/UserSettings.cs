using Carreer_manager.Enums;

namespace Carreer_manager.Models;

public sealed class UserSettings
{
    public static readonly string[] AllowedAccents =
        { "Bleu", "Green", "Orange", "Red", "Purple" };

    public static readonly string[] AllowedLanguages = { "fr", "en" };

    public Guid UserId { get; set; }
    public AppTheme Theme { get; set; } = AppTheme.System;
    public string AccentColor { get; set; } = "Vert";
    public double FontScale { get; set; } = 1.0;
    public string Language { get; set; } = "fr";
    public bool NotificationsEnabled { get; set; } = true;
    public string StartPage { get; set; } = "Home";
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public static UserSettings CreateDefault(Guid userId) => new() { UserId = userId };

    /// <summary>Corrige les valeurs invalides au lieu de planter.</summary>
    public void Normalize()
    {
        if (!Enum.IsDefined(Theme)) Theme = AppTheme.System;
        if (!AllowedAccents.Contains(AccentColor)) AccentColor = "Vert";
        FontScale = Math.Clamp(FontScale, 0.85, 1.3);
        if (!AllowedLanguages.Contains(Language)) Language = "fr";
        if (string.IsNullOrWhiteSpace(StartPage)) StartPage = "Home";
    }
}