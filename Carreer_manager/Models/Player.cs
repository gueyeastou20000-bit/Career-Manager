using Carreer_manager.Enums;

namespace Carreer_manager.Models;

public sealed class Player
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ClubId { get; set; }
    public string FullName { get; set; } = string.Empty;
    /// <summary>DateOnly.MinValue (stored as 0001-01-01) means unknown; it is not an asserted birth date.</summary>
    public DateOnly BirthDate { get; set; }
    public string PrimaryPosition { get; set; } = string.Empty;
    public string StrongFoot { get; set; } = "Right";
    public string CurrentClub { get; set; } = string.Empty;
    public string? PhotoPath { get; set; }
    public DateTimeOffset? PhotoUpdatedAt { get; set; }
    public ValidationStatus Status { get; set; } = ValidationStatus.PendingVerification;

    /// <summary>Libellé de consultation : nom du joueur suivi de son identifiant stable.</summary>
    public string DisplayName => $"{FullName} ({Id:D})";

    public int CalculateAge(DateOnly? referenceDate = null)
    {
        var today = referenceDate ?? DateOnly.FromDateTime(DateTime.Today);
        int age = today.Year - BirthDate.Year;
        if (BirthDate > today.AddYears(-age)) age--;
        return Math.Max(0, age);
    }
}
