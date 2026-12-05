using System;

namespace Carreer_manager.Services;

public enum NotificationKind
{
    Info,
    Success,
    Warning,
    Error
}

// Utilisation depuis n'importe quel module :
//   UiNotifications.Success("Profil enregistré");
//   UiNotifications.Error("Échec", "Connexion impossible.");
public static class UiNotifications
{
    public static event Action<string, string, NotificationKind>? Requested;

    public static void Show(string title, string message = "", NotificationKind kind = NotificationKind.Info)
        => Requested?.Invoke(title, message, kind);

    public static void Success(string title, string message = "") => Show(title, message, NotificationKind.Success);
    public static void Warning(string title, string message = "") => Show(title, message, NotificationKind.Warning);
    public static void Error(string title, string message = "") => Show(title, message, NotificationKind.Error);
}