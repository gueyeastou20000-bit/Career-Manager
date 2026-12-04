namespace Carreer_manager.Models;

public sealed class ScoutingReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PlayerId { get; set; }
    public Guid AuthorId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public int TechnicalRating { get; set; }
    public int TacticalRating { get; set; }
    public int PhysicalRating { get; set; }
    public int MentalRating { get; set; }
    public string QualitativeNotes { get; set; } = string.Empty;
}
