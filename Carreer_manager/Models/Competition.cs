using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Models;

/// <summary>
/// Compétition rattachée optionnellement à une ligue (championnat, coupe, tournoi).
/// </summary>
public sealed class Competition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LeagueId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Season { get; set; } = "2025-2026";
    public CompetitionType Type { get; set; } = CompetitionType.League;
    public string Country { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public string? LogoPath { get; set; }
    public DateTimeOffset? LogoUpdatedAt { get; set; }
}
