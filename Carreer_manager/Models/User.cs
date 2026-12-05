using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Models;

public sealed class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? OrganizationId { get; set; }
    public Guid? LinkedPlayerId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhotoPath { get; set; }
    public DateTimeOffset? PhotoUpdatedAt { get; set; }
    public UserRole Role { get; set; } = UserRole.Scout;
    public bool IsActive { get; set; } = true;
}
