namespace Carreer_manager.Models;

public sealed class League
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public int Tier { get; set; } = 1;
    public string? LogoPath { get; set; }
    public DateTimeOffset? LogoUpdatedAt { get; set; }
}
