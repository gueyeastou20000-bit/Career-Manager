namespace Carreer_manager.Enums;

/// <summary>
/// Événements chronologiques d'un match (fil du match).
/// Distinct de <see cref="EventType"/>, qui décrit les actions spatiales
/// (tirs, passes clés...) rattachées à une performance individuelle.
/// Valeurs persistées dans SQLite : uniquement en ajouter.
/// </summary>
public enum MatchEventType
{
    KickOff = 0,
    HalfTime = 1,
    SecondHalfStart = 2,
    FullTime = 3,
    Goal = 4,
    OwnGoal = 5,
    PenaltyGoal = 6,
    PenaltyMissed = 7,
    YellowCard = 8,
    SecondYellowCard = 9,
    RedCard = 10,
    Substitution = 11,
    BigChance = 12,
    Injury = 13,
    ExtraTimeStart = 14,
    PenaltyShootoutStart = 15
}
