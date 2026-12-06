using Carreer_manager.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Événement chronologique d'un match (but, carton, remplacement, coup d'envoi...).
/// L'ordre chronologique est donné par (Minute, AddedTime, Sequence).
/// </summary>
public sealed class MatchEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid MatchId { get; set; }

    public MatchEventType Type { get; set; }

    /// <summary>Équipe concernée ; null pour les événements neutres (coup d'envoi, mi-temps...).</summary>
    public TeamSide? Side { get; set; }

    /// <summary>Joueur principal : buteur, joueur averti, joueur sortant, blessé...</summary>
    public Guid? PlayerId { get; set; }

    /// <summary>Joueur associé : passeur décisif ou joueur entrant.</summary>
    public Guid? RelatedPlayerId { get; set; }

    /// <summary>Minute réglementaire (0 à 120).</summary>
    public int Minute { get; set; }

    /// <summary>Temps additionnel (ex. 90+3 : Minute = 90, AddedTime = 3).</summary>
    public int AddedTime { get; set; }

    /// <summary>Ordre d'enregistrement dans le match ; attribué automatiquement si 0.</summary>
    public int Sequence { get; set; }

    /// <summary>Position sur le terrain (0 à 100), si connue.</summary>
    public double? PitchX { get; set; }

    public double? PitchY { get; set; }

    public string Description { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public string DisplayMinute =>
        AddedTime > 0 ? $"{Minute}+{AddedTime}'" : $"{Minute}'";
}
