using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Domain.Enums;

namespace Carreer_manager.Contracts;

/// <summary>
/// Point d'accès unique à la session utilisateur active pour tous les modules.
/// Gère l'ouverture, l'expiration, le renouvellement et la révocation des sessions.
/// </summary>
public interface ISessionService
{
    UserDto? CurrentUser { get; }
    UserRole? CurrentRole { get; }
    SessionDto? CurrentSession { get; }
    bool IsAuthenticated { get; }
    TimeSpan SessionLifetime { get; }
    event EventHandler? SessionChanged;

    // Réservé au module Auth / gestion de session
    Task<SessionDto> StartSessionAsync(UserDto user, string? deviceName = null, CancellationToken ct = default);
    Task<SessionDto?> RenewSessionAsync(CancellationToken ct = default);
    Task<bool> ValidateCurrentSessionAsync(CancellationToken ct = default);
    Task EndSessionAsync(CancellationToken ct = default);
    Task<IReadOnlyList<SessionDto>> GetUserSessionsAsync(Guid userId, CancellationToken ct = default);
    Task<bool> RevokeSessionAsync(Guid sessionId, CancellationToken ct = default);

    // Compatibilité synchrone legacy
    void StartSession(UserDto user);
    void EndSession();
}
