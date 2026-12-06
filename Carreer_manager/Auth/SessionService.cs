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

    private readonly SessionRepository? _sessions;
    private readonly UserRepository? _users;
    private UserDto? _currentUser;
    private UserSession? _currentSessionEntity;

    public SessionService(
        SessionRepository? sessions = null,
        UserRepository? users = null,
        TimeSpan? sessionLifetime = null)
    {
        _sessions = sessions;
        _users = users;
        SessionLifetime = sessionLifetime ?? DefaultSessionLifetime;
    }

    public TimeSpan SessionLifetime { get; }

    public UserDto? CurrentUser => IsAuthenticated ? _currentUser : null;

    public UserRole? CurrentRole => CurrentUser?.Role;

    public SessionDto? CurrentSession
        => _currentSessionEntity is null ? null : ToDto(_currentSessionEntity);

    public bool IsAuthenticated
        => _currentUser is not null
           && _currentSessionEntity is not null
           && _currentSessionEntity.IsValid();

    public event EventHandler? SessionChanged;

    public async Task<SessionDto> StartSessionAsync(UserDto user, string? deviceName = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var now = DateTimeOffset.UtcNow;
        var entity = new UserSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            SessionToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
            CreatedAt = now,
            LastActivityAt = now,
            ExpiresAt = now.Add(SessionLifetime),
            DeviceName = string.IsNullOrWhiteSpace(deviceName) ? Environment.MachineName : deviceName.Trim()
        };

        if (_sessions is not null)
        {
            await _sessions.AddAsync(entity, ct);
        }

        _currentUser = user;
        _currentSessionEntity = entity;
        SessionChanged?.Invoke(this, EventArgs.Empty);

        return ToDto(entity);
    }

    public async Task<SessionDto?> RenewSessionAsync(CancellationToken ct = default)
    {
        if (_currentUser is null || _currentSessionEntity is null)
            return null;

        if (!_currentSessionEntity.IsValid())
        {
            await EndSessionAsync(ct);
            return null;
        }

        if (_sessions is not null)
        {
            var dbSession = await _sessions.FindByIdAsync(_currentSessionEntity.Id, ct);
            if (dbSession is null || !dbSession.IsValid())
            {
                await ClearCurrentSessionAsync();
                return null;
            }
        }

        var now = DateTimeOffset.UtcNow;
        var newExpiry = now.Add(SessionLifetime);
        _currentSessionEntity.LastActivityAt = now;
        _currentSessionEntity.ExpiresAt = newExpiry;

        if (_sessions is not null)
        {
            await _sessions.RenewAsync(_currentSessionEntity.Id, newExpiry, now, ct);
        }

        SessionChanged?.Invoke(this, EventArgs.Empty);
        return ToDto(_currentSessionEntity);
    }

    public async Task<bool> ValidateCurrentSessionAsync(CancellationToken ct = default)
    {
        if (_currentUser is null || _currentSessionEntity is null)
            return false;

        if (!_currentSessionEntity.IsValid())
        {
            await ClearCurrentSessionAsync();
            return false;
        }

        if (_sessions is not null)
        {
            var dbSession = await _sessions.FindByIdAsync(_currentSessionEntity.Id, ct);
            if (dbSession is null || !dbSession.IsValid())
            {
                await ClearCurrentSessionAsync();
                return false;
            }

            _currentSessionEntity = dbSession;
        }

        if (_users is not null)
        {
            var dbUser = await _users.FindByIdAsync(_currentUser.Id, ct);
            if (dbUser is null || dbUser.Status != AccountStatus.Active)
            {
                await EndSessionAsync(ct);
                return false;
            }

            _currentUser = AuthService.ToDto(dbUser);
        }

        return true;
    }

    public async Task EndSessionAsync(CancellationToken ct = default)
    {
        if (_currentUser is null && _currentSessionEntity is null)
            return;

        if (_sessions is not null && _currentSessionEntity is not null && !_currentSessionEntity.IsRevoked)
        {
            await _sessions.RevokeAsync(_currentSessionEntity.Id, ct);
        }

        await ClearCurrentSessionAsync();
    }

    public async Task<IReadOnlyList<SessionDto>> GetUserSessionsAsync(Guid userId, CancellationToken ct = default)
    {
        if (_sessions is null)
        {
            return _currentSessionEntity is not null && _currentSessionEntity.UserId == userId
                ? new[] { ToDto(_currentSessionEntity) }
                : Array.Empty<SessionDto>();
        }

        var list = await _sessions.GetByUserAsync(userId, ct);
        return list.Select(ToDto).ToArray();
    }

    public async Task<bool> RevokeSessionAsync(Guid sessionId, CancellationToken ct = default)
    {
        bool revoked = false;
        if (_sessions is not null)
        {
            revoked = await _sessions.RevokeAsync(sessionId, ct);
        }

        if (_currentSessionEntity is not null && _currentSessionEntity.Id == sessionId)
        {
            _currentSessionEntity.RevokedAt = DateTimeOffset.UtcNow;
            await ClearCurrentSessionAsync();
            revoked = true;
        }

        return revoked;
    }

    public void StartSession(UserDto user)
    {
        StartSessionAsync(user).GetAwaiter().GetResult();
    }

    public void EndSession()
    {
        EndSessionAsync().GetAwaiter().GetResult();
    }

    private Task ClearCurrentSessionAsync()
    {
        _currentUser = null;
        _currentSessionEntity = null;
        SessionChanged?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    private static SessionDto ToDto(UserSession s)
    {
        bool expired = s.IsExpired();
        return new SessionDto(
            SessionId: s.Id,
            UserId: s.UserId,
            CreatedAt: s.CreatedAt,
            ExpiresAt: s.ExpiresAt,
            LastActivityAt: s.LastActivityAt,
            RevokedAt: s.RevokedAt,
            DeviceName: s.DeviceName,
            IsActive: !s.IsRevoked && !expired,
            IsExpired: expired);
    }
}
