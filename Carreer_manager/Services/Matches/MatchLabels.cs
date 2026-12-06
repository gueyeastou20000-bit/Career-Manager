using Carreer_manager.Enums;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Libellés français des énumérations du module matchs.
/// </summary>
public static class MatchLabels
{
    public static string Status(MatchStatus status) => status switch
    {
        MatchStatus.Scheduled => "Programmé",
        MatchStatus.Live => "En cours",
        MatchStatus.Finished => "Terminé",
        MatchStatus.Postponed => "Reporté",
        MatchStatus.Cancelled => "Annulé",
        _ => status.ToString()
    };

    public static string Side(TeamSide side) => side == TeamSide.Home ? "Domicile" : "Extérieur";

    public static string EventType(MatchEventType type) => type switch
    {
        MatchEventType.KickOff => "Coup d'envoi",
        MatchEventType.HalfTime => "Mi-temps",
        MatchEventType.SecondHalfStart => "Reprise",
        MatchEventType.FullTime => "Fin du match",
        MatchEventType.Goal => "But",
        MatchEventType.OwnGoal => "But contre son camp",
        MatchEventType.PenaltyGoal => "Penalty marqué",
        MatchEventType.PenaltyMissed => "Penalty manqué",
        MatchEventType.YellowCard => "Carton jaune",
        MatchEventType.SecondYellowCard => "Second carton jaune",
        MatchEventType.RedCard => "Carton rouge",
        MatchEventType.Substitution => "Remplacement",
        MatchEventType.BigChance => "Occasion importante",
        MatchEventType.Injury => "Blessure",
        MatchEventType.ExtraTimeStart => "Début des prolongations",
        MatchEventType.PenaltyShootoutStart => "Séance de tirs au but",
        _ => type.ToString()
    };

    public static string Role(UserRole role) => role switch
    {
        UserRole.Scout => "Scout",
        UserRole.VideoAnalyst => "Analyste vidéo",
        UserRole.Manager => "Manager",
        UserRole.Player => "Joueur",
        UserRole.DataModerator => "Modérateur de données",
        UserRole.SystemAdmin => "Administrateur",
        _ => role.ToString()
    };
}
