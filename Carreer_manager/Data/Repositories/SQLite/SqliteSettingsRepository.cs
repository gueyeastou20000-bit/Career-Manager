using Carreer_manager.Data.Repositories.Contracts;
using Carreer_manager.Enums;
using Carreer_manager.Models;
using System.Globalization;

namespace Carreer_manager.Data.Repositories.SQLite;

public sealed class SqliteSettingsRepository : ISettingsRepository
{
    private readonly DatabaseConnectionFactory _factory;

    public SqliteSettingsRepository(DatabaseConnectionFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
    }

    public UserSettings Get(Guid userId)
    {
        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
SELECT Theme, AccentColor, FontScale, Language, NotificationsEnabled, StartPage, UpdatedAt
FROM UserSettings
WHERE UserId = $userId;";
        command.Parameters.AddWithValue("$userId", userId.ToString());

        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return UserSettings.CreateDefault(userId);

        var settings = new UserSettings
        {
            UserId = userId,
            Theme = Enum.TryParse<AppTheme>(reader.GetString(0), out var theme) ? theme : AppTheme.System,
            AccentColor = reader.GetString(1),
            FontScale = reader.GetDouble(2),
            Language = reader.GetString(3),
            NotificationsEnabled = reader.GetInt32(4) == 1,
            StartPage = reader.GetString(5),
            UpdatedAt = DateTimeOffset.TryParse(reader.GetString(6), CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var updated) ? updated : DateTimeOffset.UtcNow
        };

        settings.Normalize();
        return settings;
    }

    public void Save(UserSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        settings.Normalize();
        settings.UpdatedAt = DateTimeOffset.UtcNow;

        using var connection = _factory.CreateOpenConnection();
        using var command = connection.CreateCommand();
        command.CommandText = @"
INSERT INTO UserSettings
    (UserId, Theme, AccentColor, FontScale, Language, NotificationsEnabled, StartPage, UpdatedAt)
VALUES
    ($userId, $theme, $accent, $font, $lang, $notif, $start, $updated)
ON CONFLICT(UserId) DO UPDATE SET
    Theme = $theme,
    AccentColor = $accent,
    FontScale = $font,
    Language = $lang,
    NotificationsEnabled = $notif,
    StartPage = $start,
    UpdatedAt = $updated;";

        command.Parameters.AddWithValue("$userId", settings.UserId.ToString());
        command.Parameters.AddWithValue("$theme", settings.Theme.ToString());
        command.Parameters.AddWithValue("$accent", settings.AccentColor);
        command.Parameters.AddWithValue("$font", settings.FontScale);
        command.Parameters.AddWithValue("$lang", settings.Language);
        command.Parameters.AddWithValue("$notif", settings.NotificationsEnabled ? 1 : 0);
        command.Parameters.AddWithValue("$start", settings.StartPage);
        command.Parameters.AddWithValue("$updated", settings.UpdatedAt.ToString("o", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
    }

    public UserSettings Reset(Guid userId)
    {
        var defaults = UserSettings.CreateDefault(userId);
        Save(defaults);
        return defaults;
    }
}