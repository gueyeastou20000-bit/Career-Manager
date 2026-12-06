using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Événement enrichi des noms des joueurs et de l'équipe, prêt à afficher.
/// </summary>
public sealed record MatchTimelineEntry(
    MatchEvent Event,
    string? TeamName,
    string? PlayerName,
    string? RelatedPlayerName)
{
    public string Minute => Event.DisplayMinute;

    public string Title => MatchLabels.EventType(Event.Type);

    public bool IsHome => Event.Side == TeamSide.Home;

    public bool IsNeutral => !Event.Side.HasValue;

    public string Detail
    {
        get
        {
            string main = PlayerName ?? string.Empty;
            string related = Event.Type switch
            {
                MatchEventType.Substitution when RelatedPlayerName is not null => $"{RelatedPlayerName} remplace {PlayerName}",
                MatchEventType.Goal or MatchEventType.BigChance when RelatedPlayerName is not null => $"{main} (passe : {RelatedPlayerName})",
                _ => main
            };
            var parts = new[] { related, TeamName, Event.Description }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            return string.Join(" · ", parts);
        }
    }

    /// <summary>Glyphe Segoe Fluent Icons associé au type.</summary>
    public string Glyph => Event.Type switch
    {
        MatchEventType.Goal or MatchEventType.PenaltyGoal or MatchEventType.OwnGoal => "",
        MatchEventType.YellowCard or MatchEventType.SecondYellowCard or MatchEventType.RedCard => "",
        MatchEventType.Substitution => "",
        MatchEventType.Injury => "",
        MatchEventType.PenaltyMissed => "",
        MatchEventType.BigChance => "",
        _ => ""
    };
}
