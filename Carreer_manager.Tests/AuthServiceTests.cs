using Carreer_manager.Auth;
using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Xunit;

namespace Carreer_manager.Tests;

public sealed class AuthServiceTests
{
    [Fact]
    public async Task Login_WithSeededAdmin_SucceedsAndStartsSession()
    {
        await using var env = await TestEnvironment.CreateAsync();

        var result = await env.AuthService.LoginAsync("admin@careermanager.local", "Admin@1234");

        Assert.True(result.Success);
        Assert.NotNull(result.User);
        Assert.Equal(UserRole.Admin, result.User!.Role);
        Assert.NotNull(result.Session);
        Assert.True(env.SessionService.IsAuthenticated);
        Assert.Equal(result.User.Id, env.SessionService.CurrentUser!.Id);
    }

    [Theory]
    [InlineData("", "Admin@1234", AuthService.ErrEmptyFields)]
    [InlineData("admin@careermanager.local", "", AuthService.ErrEmptyFields)]
    [InlineData("not-an-email", "Admin@1234", AuthService.ErrInvalidEmail)]
    [InlineData("admin@careermanager.local", "WrongPass123", AuthService.ErrInvalidCreds)]
    [InlineData("unknown@careermanager.local", "Admin@1234", AuthService.ErrInvalidCreds)]
    [InlineData("pending@careermanager.local", "Demo@1234", AuthService.ErrAccountPending)]
    [InlineData("suspended@careermanager.local", "Demo@1234", AuthService.ErrAccountSuspended)]
    public async Task Login_InvalidOrBlockedCases_ReturnExpectedErrorCode(string email, string password, string expectedCode)
    {
        await using var env = await TestEnvironment.CreateAsync();

        var result = await env.AuthService.LoginAsync(email, password);

        Assert.False(result.Success);
        Assert.Equal(expectedCode, result.ErrorCode);
        Assert.False(env.SessionService.IsAuthenticated);
    }

    [Fact]
    public async Task Register_ValidRequest_CreatesPendingAccountWithoutStartingSession()
    {
        await using var env = await TestEnvironment.CreateAsync();

        var req = new RegisterRequest(
            Email: "nouveau.scout@club.fr",
            Password: "Password123",
            ConfirmPassword: "Password123",
            FullName: "Jean Dupont",
            RequestedRole: UserRole.Scout,
            OrganizationId: MockDataSeeder.ClubLyonId);

        var result = await env.AuthService.RegisterAsync(req);

        Assert.True(result.Success);
        Assert.NotNull(result.User);
        Assert.Equal(AccountStatus.PendingValidation, result.User!.Status);
        Assert.Equal(UserRole.Scout, result.User.Role);
        Assert.Equal(MockDataSeeder.ClubLyonId, result.User.OrganizationId);
        Assert.False(env.SessionService.IsAuthenticated);
    }

    [Fact]
    public async Task Register_PrivilegedRole_IsRejected()
    {
        await using var env = await TestEnvironment.CreateAsync();

        var req = new RegisterRequest(
            Email: "hacker@club.fr",
            Password: "Password123",
            ConfirmPassword: "Password123",
            FullName: "Bad Actor",
            RequestedRole: UserRole.SystemAdmin);

        var result = await env.AuthService.RegisterAsync(req);

        Assert.False(result.Success);
        Assert.Equal(AuthService.ErrRoleNotAllowed, result.ErrorCode);
    }

    [Theory]
    [InlineData("weak", "weak", AuthService.ErrPasswordWeak)]
    [InlineData("Password123", "Different123", AuthService.ErrPasswordMismatch)]
    public async Task Register_PasswordValidation_EnforcesRules(string pwd, string confirm, string expectedCode)
    {
        await using var env = await TestEnvironment.CreateAsync();

        var req = new RegisterRequest("valid.user@club.fr", pwd, confirm, "Test User", UserRole.Player);
        var result = await env.AuthService.RegisterAsync(req);

        Assert.False(result.Success);
        Assert.Equal(expectedCode, result.ErrorCode);
    }

    [Fact]
    public async Task ChangePassword_ValidCurrentPassword_AllowsLoginWithNewPassword()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var login = await env.AuthService.LoginAsync("player@careermanager.local", "Demo@1234");
        Assert.True(login.Success);

        var changeRes = await env.AuthService.ChangePasswordAsync(
            login.User!.Id,
            "Demo@1234",
            "NewSecure@2026",
            "NewSecure@2026");

        Assert.True(changeRes.Success);
        await env.AuthService.LogoutAsync();

        var oldLogin = await env.AuthService.LoginAsync("player@careermanager.local", "Demo@1234");
        Assert.False(oldLogin.Success);

        var newLogin = await env.AuthService.LoginAsync("player@careermanager.local", "NewSecure@2026");
        Assert.True(newLogin.Success);
    }
}
