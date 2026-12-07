namespace Carreer_manager.Models;

/// <summary>Competition fields represented by the existing SQLite Competitions table.</summary>
public sealed class Competition
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LeagueId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Season { get; set; } = string.Empty;
    /// <summary>Stored as the integer already defined by the existing schema.</summary>
    public int Type { get; set; }
    public string Country { get; set; } = string.Empty;
    public DateOnly? StartDate { get; set; }
    public DateOnly? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
}
