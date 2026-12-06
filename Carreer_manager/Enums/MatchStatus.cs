namespace Carreer_manager.Enums;

/// <summary>
/// État d'un match. Les valeurs numériques sont persistées dans SQLite :
/// ne jamais les renuméroter, uniquement en ajouter.
/// </summary>
public enum MatchStatus
{
    Scheduled = 0,
    Live = 1,
    Finished = 2,
    Postponed = 3,
    Cancelled = 4
}
