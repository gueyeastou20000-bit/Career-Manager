using Carreer_manager.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Services.Matches;

/// <summary>
/// Règles de cohérence des événements d'un match.
/// Convention : pour un but contre son camp, Side et PlayerId désignent l'équipe
/// et le joueur fautifs ; le but est compté pour l'adversaire.
/// </summary>
public static class MatchEventRules
{
    public const int MaxMinute = 120;
    public const int MaxAddedTime = 30;

    private static readonly MatchEventType[] NeutralTypes =
    {
        MatchEventType.KickOff, MatchEventType.HalfTime, MatchEventType.SecondHalfStart,
        MatchEventType.FullTime, MatchEventType.ExtraTimeStart, MatchEventType.PenaltyShootoutStart
    };

    private static readonly MatchEventType[] SendingOffTypes =
    {
        MatchEventType.SecondYellowCard, MatchEventType.RedCard
    };

    /// <summary>Événement de déroulement, sans équipe ni joueur.</summary>
    public static bool IsNeutral(MatchEventType type) => NeutralTypes.Contains(type);

    /// <summary>Le joueur principal est obligatoire (toutes les actions sauf l'occasion).</summary>
    public static bool RequiresPlayer(MatchEventType type) =>
        !IsNeutral(type) && type != MatchEventType.BigChance;

    /// <summary>Joueur associé : passeur (but) ou entrant (remplacement).</summary>
    public static bool AllowsRelatedPlayer(MatchEventType type) =>
        type is MatchEventType.Goal or MatchEventType.Substitution or MatchEventType.BigChance;

    public static bool RequiresRelatedPlayer(MatchEventType type) => type == MatchEventType.Substitution;

    public static string PlayerLabel(MatchEventType type) => type switch
    {
        MatchEventType.Goal or MatchEventType.PenaltyGoal => "Buteur",
        MatchEventType.OwnGoal => "Joueur (contre son camp)",
        MatchEventType.PenaltyMissed => "Tireur",
        MatchEventType.Substitution => "Joueur sortant",
        MatchEventType.Injury => "Joueur blessé",
        MatchEventType.BigChance => "Joueur (facultatif)",
        _ => "Joueur"
    };

    public static string RelatedPlayerLabel(MatchEventType type) => type switch
    {
        MatchEventType.Substitution => "Joueur entrant",
        MatchEventType.BigChance => "Passeur (facultatif)",
        _ => "Passeur décisif (facultatif)"
    };

    /// <summary>Équipe qui marque grâce à cet événement, ou null.</summary>
    public static TeamSide? ScoringSide(MatchEvent e) => e.Type switch
    {
        MatchEventType.Goal or MatchEventType.PenaltyGoal => e.Side,
        MatchEventType.OwnGoal when e.Side.HasValue =>
            e.Side == TeamSide.Home ? TeamSide.Away : TeamSide.Home,
        _ => null
    };

    /// <summary>Vérifications propres à l'événement, indépendantes du reste du match.</summary>
    public static List<string> Validate(MatchEvent e)
    {
        var errors = new List<string>();
        if (!Enum.IsDefined(e.Type)) errors.Add("Type d'événement inconnu.");
        if (e.MatchId == Guid.Empty) errors.Add("L'événement doit être rattaché à un match.");
        if (e.Minute is < 0 or > MaxMinute) errors.Add($"La minute doit être comprise entre 0 et {MaxMinute}.");
        if (e.AddedTime is < 0 or > MaxAddedTime) errors.Add($"Le temps additionnel doit être compris entre 0 et {MaxAddedTime}.");
        if (e.AddedTime > 0 && e.Minute is not (45 or 90 or 105 or 120))
            errors.Add("Le temps additionnel ne s'applique qu'aux minutes 45, 90, 105 ou 120.");
        if (e.PitchX is < 0 or > 100 || e.PitchY is < 0 or > 100)
            errors.Add("La position sur le terrain doit être comprise entre 0 et 100.");
        if (e.Description.Length > 500)
            errors.Add("La description dépasse 500 caractères.");

        if (IsNeutral(e.Type))
        {
            if (e.Side.HasValue || e.PlayerId.HasValue || e.RelatedPlayerId.HasValue)
                errors.Add("Un événement de déroulement (coup d'envoi, mi-temps, fin…) ne concerne ni équipe ni joueur.");
            return errors;
        }

        if (!e.Side.HasValue) errors.Add("L'équipe concernée est obligatoire.");
        if (RequiresPlayer(e.Type) && !e.PlayerId.HasValue) errors.Add("Le joueur concerné est obligatoire.");
        if (RequiresRelatedPlayer(e.Type) && !e.RelatedPlayerId.HasValue) errors.Add("Le joueur entrant est obligatoire.");
        if (!AllowsRelatedPlayer(e.Type) && e.RelatedPlayerId.HasValue)
            errors.Add("Ce type d'événement n'accepte pas de joueur associé.");
        if (e.PlayerId.HasValue && e.PlayerId == e.RelatedPlayerId)
            errors.Add("Le joueur principal et le joueur associé doivent être différents.");

        return errors;
    }

    /// <summary>
    /// Vérifications dépendant de la chronologie (cartons, expulsions, remplacements).
    /// <paramref name="others"/> contient les autres événements du match.
    /// </summary>
    public static List<string> ValidateAgainstTimeline(MatchEvent e, IReadOnlyList<MatchEvent> others)
    {
        var errors = new List<string>();
        if (!e.PlayerId.HasValue)
            return errors;

        var before = others
            .Where(o => o.Id != e.Id && Compare(o, e) < 0)
            .ToList();
        Guid player = e.PlayerId.Value;

        if (before.Any(o => o.PlayerId == player && SendingOffTypes.Contains(o.Type)))
            errors.Add("Ce joueur a déjà été expulsé à ce moment du match.");

        if (before.Any(o => o.Type == MatchEventType.Substitution && o.PlayerId == player))
            errors.Add("Ce joueur est déjà sorti du terrain à ce moment du match.");

        if (e.Type == MatchEventType.SecondYellowCard &&
            !before.Any(o => o.PlayerId == player && o.Type == MatchEventType.YellowCard))
            errors.Add("Un second carton jaune nécessite un premier carton jaune antérieur.");

        if (e.Type == MatchEventType.YellowCard &&
            before.Count(o => o.PlayerId == player && o.Type == MatchEventType.YellowCard) >= 1)
            errors.Add("Le joueur a déjà un carton jaune : utilisez « Second carton jaune ».");

        if (e.Type == MatchEventType.Substitution && e.RelatedPlayerId.HasValue &&
            others.Any(o => o.Id != e.Id && o.Type == MatchEventType.Substitution && o.RelatedPlayerId == e.RelatedPlayerId))
            errors.Add("Le joueur entrant est déjà entré en jeu dans ce match.");

        return errors;
    }

    /// <summary>Ordre chronologique : minute, temps additionnel, séquence.</summary>
    public static int Compare(MatchEvent a, MatchEvent b)
    {
        int c = a.Minute.CompareTo(b.Minute);
        if (c != 0) return c;
        c = a.AddedTime.CompareTo(b.AddedTime);
        if (c != 0) return c;
        if (a.Sequence == 0 || b.Sequence == 0) return a.Sequence == b.Sequence ? 0 : (a.Sequence == 0 ? 1 : -1);
        return a.Sequence.CompareTo(b.Sequence);
    }
}
