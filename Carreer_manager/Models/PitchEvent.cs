using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Models;

public sealed class PitchEvent
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MatchPerformanceId { get; set; }
    public EventType Type { get; set; }
    public double StartX { get; set; }
    public double StartY { get; set; }
    public double EndX { get; set; }
    public double EndY { get; set; }
    public int VideoTimestampSec { get; set; }
}
