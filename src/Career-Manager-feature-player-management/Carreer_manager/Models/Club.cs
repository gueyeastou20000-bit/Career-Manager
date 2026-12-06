namespace Carreer_manager.Models;

public sealed class Club
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? LeagueId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string? LogoPath { get; set; }
    public DateTimeOffset? LogoUpdatedAt { get; set; }
}
