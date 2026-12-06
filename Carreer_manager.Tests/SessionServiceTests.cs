using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Domain.Enums;
using Xunit;

namespace Carreer_manager.Tests;

public sealed class SessionServiceTests
{
    [Fact]
    public async Task Session_StartRenewAndRevoke_UpdatesStateAndPersistence()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var login = await env.AuthService.LoginAsync("scout@careermanager.local", "Demo@1234");
        Assert.True(login.Success);

        var initialExpiry = env.SessionService.CurrentSession!.ExpiresAt;
        await Task.Delay(30);

        var renewed = await env.SessionService.RenewSessionAsync();
        Assert.NotNull(renewed);
        Assert.True(renewed!.ExpiresAt > initialExpiry);

        var history = await env.SessionService.GetUserSessionsAsync(login.User!.Id);
        Assert.Single(history);
        Assert.True(history[0].IsActive);

        bool revoked = await env.SessionService.RevokeSessionAsync(renewed.SessionId);
        Assert.True(revoked);
        Assert.False(env.SessionService.IsAuthenticated);
    }

    [Fact]
    public async Task Session_WhenExpired_ValidateReturnsFalseAndClearsSession()
    {
        await using var env = await TestEnvironment.CreateAsync(TimeSpan.FromMilliseconds(40));
        var login = await env.AuthService.LoginAsync("manager@careermanager.local", "Demo@1234");
        Assert.True(login.Success);

        await Task.Delay(90);

        bool valid = await env.SessionService.ValidateCurrentSessionAsync();
        Assert.False(valid);
        Assert.False(env.SessionService.IsAuthenticated);
        Assert.Null(env.SessionService.CurrentUser);
    }
}
