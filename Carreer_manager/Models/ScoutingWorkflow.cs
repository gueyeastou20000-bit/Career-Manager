using Carreer_manager.Enums;

namespace Carreer_manager.Models;

/// <summary>État d'un accord entre un Manager et un Scout. Valeurs persistées.</summary>
public enum EngagementStatus
{
    Proposed = 0,
    Accepted = 1,
    Declined = 2,
    Ended = 3
}

/// <summary>Avis final du scout sur le joueur. Valeurs persistées.</summary>
public enum ScoutVerdict
{
    Recruit = 0,
    Follow = 1,
    NotPriority = 2
}

/// <summary>Cycle de vie d'un dossier joueur. Valeurs persistées.</summary>
public enum ScoutReportStatus
{
    Draft = 0,
    Sent = 1
}

/// <summary>Niveau de pratique d'un joueur. Valeurs persistées.</summary>
public enum PlayerLevel
{
    Professional = 0,
    SemiProfessional = 1,
    Amateur = 2
}

/// <summary>Accord de collaboration : le Manager propose, le Scout accepte ou refuse.
/// La rémunération est négociée hors application (WhatsApp) et seulement résumée ici.</summary>
public sealed class ScoutEngagement
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ManagerId { get; set; }
    public Guid ScoutId { get; set; }
    public string ManagerName { get; set; } = string.Empty;
    public string ScoutName { get; set; } = string.Empty;
    public string Mission { get; set; } = string.Empty;
    public string ContractTerms { get; set; } = string.Empty;
    public string WhatsAppContact { get; set; } = string.Empty;
    public EngagementStatus Status { get; set; } = EngagementStatus.Proposed;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? RespondedAt { get; set; }
}

/// <summary>Dossier joueur rédigé par un scout : stats, analyse vidéo, jugement et avis.</summary>
public sealed class ScoutDossier
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string PlayerClub { get; set; } = string.Empty;
    public Guid AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public Guid? EngagementId { get; set; }
    public Guid? ManagerId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public string Title { get; set; } = string.Empty;
    public int TechnicalRating { get; set; } = 5;
    public int TacticalRating { get; set; } = 5;
    public int PhysicalRating { get; set; } = 5;
    public int MentalRating { get; set; } = 5;
    public string StatsSnapshot { get; set; } = string.Empty;
    public string VideoAnalysis { get; set; } = string.Empty;
    public string Strengths { get; set; } = string.Empty;
    public string Weaknesses { get; set; } = string.Empty;
    /// <summary>Résumé / jugement général du scout (colonne historique QualitativeNotes).</summary>
    public string Summary { get; set; } = string.Empty;
    public ScoutVerdict Verdict { get; set; } = ScoutVerdict.Follow;
    public ScoutReportStatus Status { get; set; } = ScoutReportStatus.Draft;
    public DateTimeOffset? SentAt { get; set; }
    public string ManagerFeedback { get; set; } = string.Empty;

    public double AverageRating => (TechnicalRating + TacticalRating + PhysicalRating + MentalRating) / 4.0;
}

/// <summary>Match déclaré par un joueur amateur / semi-pro, à confirmer par un modérateur.</summary>
public sealed class SubmittedMatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public Guid SubmittedByUserId { get; set; }
    public string CompetitionLabel { get; set; } = string.Empty;
    public string HomeTeam { get; set; } = string.Empty;
    public string AwayTeam { get; set; } = string.Empty;
    public int HomeScore { get; set; }
    public int AwayScore { get; set; }
    public DateOnly PlayedOn { get; set; }
    public int MinutesPlayed { get; set; }
    public int Goals { get; set; }
    public int Assists { get; set; }
    public string Notes { get; set; } = string.Empty;
    public ValidationStatus Status { get; set; } = ValidationStatus.PendingVerification;
    public string ReviewComment { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

/// <summary>Vidéo d'un joueur (fichier local ou lien), avec son statut de modération.</summary>
public sealed class PlayerVideo
{
    public Guid Id { get; set; }
    public Guid PlayerId { get; set; }
    public string PlayerName { get; set; } = string.Empty;
    public string ClubName { get; set; } = string.Empty;
    public string Position { get; set; } = string.Empty;
    public PlayerLevel Level { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public ValidationStatus Status { get; set; }
    public DateTimeOffset AddedAt { get; set; }

    public bool IsLink => Source.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
        || Source.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
}

public static class ScoutingLabels
{
    public static string Label(this EngagementStatus status) => status switch
    {
        EngagementStatus.Proposed => "Proposition en attente",
        EngagementStatus.Accepted => "Accord actif",
        EngagementStatus.Declined => "Refusée",
        EngagementStatus.Ended => "Terminé",
        _ => status.ToString()
    };

    public static string Label(this ScoutVerdict verdict) => verdict switch
    {
        ScoutVerdict.Recruit => "À recruter",
        ScoutVerdict.Follow => "À suivre",
        ScoutVerdict.NotPriority => "Pas prioritaire",
        _ => verdict.ToString()
    };

    public static string Label(this ScoutReportStatus status) => status switch
    {
        ScoutReportStatus.Draft => "Brouillon",
        ScoutReportStatus.Sent => "Envoyé au manager",
        _ => status.ToString()
    };

    public static string Label(this PlayerLevel level) => level switch
    {
        PlayerLevel.Professional => "Professionnel",
        PlayerLevel.SemiProfessional => "Semi-pro",
        PlayerLevel.Amateur => "Amateur",
        _ => level.ToString()
    };
}
