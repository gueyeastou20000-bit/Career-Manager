using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Xunit;

namespace Carreer_manager.Tests;

public sealed class IdentityAccessServiceTests
{
    [Fact]
    public async Task GetCurrentContext_WhenUnauthenticated_ReturnsUnauthenticatedAndNullAiContext()
    {
        await using var env = await TestEnvironment.CreateAsync();

        var ctx = await env.IdentityAccessService.GetCurrentContextAsync();
        var aiCtx = await env.IdentityAccessService.TryCreateVerifiedAssistantContextAsync();

        Assert.False(ctx.IsAuthenticated);
        Assert.Equal(IdentityStatusCode.Unauthenticated, ctx.StatusCode);
        Assert.Null(aiCtx);
    }

    [Fact]
    public async Task GetCurrentContext_ForScout_ScopesToAttachedClubsAndCompetitions()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var login = await env.AuthService.LoginAsync("scout@careermanager.local", "Demo@1234");
        Assert.True(login.Success);

        var ctx = await env.IdentityAccessService.GetCurrentContextAsync();
        var aiCtx = await env.IdentityAccessService.TryCreateVerifiedAssistantContextAsync();

        Assert.True(ctx.CanAccess);
        Assert.Equal(UserRole.Scout, ctx.Role);
        Assert.False(ctx.HasGlobalScope);
        Assert.Contains(MockDataSeeder.ClubPsgId, ctx.AttachedClubIds);
        Assert.Contains(MockDataSeeder.ClubOmId, ctx.AttachedClubIds);
        Assert.DoesNotContain(MockDataSeeder.ClubArsenalId, ctx.AttachedClubIds);

        Assert.True(await env.IdentityAccessService.CanAccessCompetitionAsync(MockDataSeeder.CompLigue1Id));
        Assert.False(await env.IdentityAccessService.CanAccessCompetitionAsync(MockDataSeeder.CompPremierLeagueId));
        Assert.True(await env.IdentityAccessService.HasPermissionAsync("ai.scout.use"));
        Assert.False(await env.IdentityAccessService.HasPermissionAsync("ai.admin.use"));

        Assert.NotNull(aiCtx);
        Assert.Equal(UserRole.Scout, aiCtx!.RequesterRole);
        Assert.Equal(MockDataSeeder.ClubPsgId, aiCtx.OrganizationId);
    }

    [Fact]
    public async Task GetCurrentContext_WhenAccountSuspendedAfterLogin_RevokesAccess()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var login = await env.AuthService.LoginAsync("player@careermanager.local", "Demo@1234");
        Assert.True(login.Success);

        // Un admin suspend le compte en base pendant que la session existe
        await env.AccountService.UpdateAccountStatusAsync(login.User!.Id, AccountStatus.Suspended);

        var ctx = await env.IdentityAccessService.GetCurrentContextAsync();
        Assert.False(ctx.CanAccess);
        Assert.Equal(IdentityStatusCode.SessionRevoked, ctx.StatusCode);
        Assert.False(env.SessionService.IsAuthenticated);
    }

    [Fact]
    public async Task GetCurrentContext_ForAdmin_GrantsGlobalScope()
    {
        await using var env = await TestEnvironment.CreateAsync();
        await env.AuthService.LoginAsync("admin@careermanager.local", "Admin@1234");

        var ctx = await env.IdentityAccessService.GetCurrentContextAsync();

        Assert.True(ctx.CanAccess);
        Assert.True(ctx.HasGlobalScope);
        Assert.True(await env.IdentityAccessService.CanAccessClubAsync(MockDataSeeder.ClubArsenalId));
        Assert.True(await env.IdentityAccessService.CanAccessCompetitionAsync(MockDataSeeder.CompPremierLeagueId));
        Assert.True(await env.IdentityAccessService.HasPermissionAsync("ai.admin.use"));
    }
}
