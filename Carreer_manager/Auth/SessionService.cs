using System.Security.Cryptography;
using Carreer_manager.Contracts;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Models;

namespace Carreer_manager.Auth;

public sealed class SessionService : ISessionService
{
    public static readonly TimeSpan DefaultSessionLifetime = TimeSpan.FromHours(8);
    private readonly SessionRepository _sessions;
    private readonly UserRepository _users;
    private UserDto? _currentUser;
    private UserSession? _current;
    public SessionService(SessionRepository sessions, UserRepository users, TimeSpan? lifetime = null) { _sessions = sessions; _users = users; SessionLifetime = lifetime ?? DefaultSessionLifetime; }
    public TimeSpan SessionLifetime { get; }
    public UserDto? CurrentUser => IsAuthenticated ? _currentUser : null;
    public UserRole? CurrentRole => CurrentUser?.Role;
    public SessionDto? CurrentSession => _current is null ? null : ToDto(_current);
    public bool IsAuthenticated => _currentUser is not null && _current is not null && _current.IsValid();
    public event EventHandler? SessionChanged;

    public async Task<SessionDto> StartSessionAsync(UserDto user, string? deviceName = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        var persisted = await _users.FindByIdAsync(user.Id, ct);
        if (persisted is null || !persisted.IsActive || !Enum.IsDefined(typeof(UserRole), persisted.Role) || persisted.Role != user.Role)
            throw new UnauthorizedAccessException("Impossible d'ouvrir une session pour cette identité.");
        var now = DateTimeOffset.UtcNow; _current = new UserSession { UserId = persisted.Id, SessionToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)), CreatedAt = now, LastActivityAt = now, ExpiresAt = now.Add(SessionLifetime), DeviceName = string.IsNullOrWhiteSpace(deviceName) ? Environment.MachineName : deviceName.Trim() }; await _sessions.AddAsync(_current, ct); await _sessions.PurgeExpiredAsync(ct); _currentUser = AuthService.ToDto(persisted); SessionChanged?.Invoke(this, EventArgs.Empty); return ToDto(_current);
    }
    public async Task<SessionDto?> RenewSessionAsync(CancellationToken ct = default) { if (!IsAuthenticated) return null; var db = await _sessions.FindByIdAsync(_current!.Id, ct); if (db is null || !db.IsValid()) { await EndSessionAsync(ct); return null; } var now = DateTimeOffset.UtcNow; _current.ExpiresAt = now.Add(SessionLifetime); _current.LastActivityAt = now; await _sessions.RenewAsync(_current.Id, _current.ExpiresAt, now, ct); SessionChanged?.Invoke(this, EventArgs.Empty); return ToDto(_current); }
    public async Task<bool> ValidateCurrentSessionAsync(CancellationToken ct = default) { if (_current is null || _currentUser is null) return false; var db = await _sessions.FindByIdAsync(_current.Id, ct); var user = await _users.FindByIdAsync(_currentUser.Id, ct); if (db is null || !db.IsValid() || user is null || !user.IsActive) { await EndSessionAsync(ct); return false; } _current = db; _currentUser = AuthService.ToDto(user); return true; }
    public async Task EndSessionAsync(CancellationToken ct = default) { if (_current is not null && !_current.IsRevoked) await _sessions.RevokeAsync(_current.Id, ct); _current = null; _currentUser = null; SessionChanged?.Invoke(this, EventArgs.Empty); }
    public async Task<IReadOnlyList<SessionDto>> GetUserSessionsAsync(Guid userId, CancellationToken ct = default) => (await _sessions.GetByUserAsync(userId, ct)).Select(ToDto).ToArray();
    public async Task<bool> RevokeSessionAsync(Guid id, CancellationToken ct = default) { if (_current is null || _current.Id != id) return false; bool ok = await _sessions.RevokeAsync(id, ct); _current = null; _currentUser = null; SessionChanged?.Invoke(this, EventArgs.Empty); return ok; }
    public void StartSession(UserDto user) => StartSessionAsync(user).GetAwaiter().GetResult();
    public void EndSession() => EndSessionAsync().GetAwaiter().GetResult();
    private static SessionDto ToDto(UserSession s) => new(s.Id, s.UserId, s.CreatedAt, s.ExpiresAt, s.LastActivityAt, s.RevokedAt, s.DeviceName, s.IsValid(), s.IsExpired());
}
