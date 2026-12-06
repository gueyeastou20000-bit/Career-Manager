using Carreer_manager.Contracts.DTOs;
using Carreer_manager.Data;
using Carreer_manager.Domain.Enums;
using Carreer_manager.Services;
using Xunit;

namespace Carreer_manager.Tests;

public sealed class AccountClubLeagueCompetitionTests
{
    [Fact]
    public async Task Seeder_IsIdempotent_AndPopulatesExpectedMockData()
    {
        await using var env = await TestEnvironment.CreateAsync();

        // Deuxième exécution du seed ne duplique pas les données
        await env.Initializer.InitializeAsync();

        var leagues = await env.LeagueCompetitionService.GetLeaguesAsync();
        var clubs = await env.ClubService.GetAllAsync();
        var competitions = await env.LeagueCompetitionService.GetCompetitionsAsync();
        var users = await env.AccountService.GetAllUsersAsync();

        Assert.Equal(5, leagues.Count);
        Assert.Equal(10, clubs.Count);
        Assert.Equal(6, competitions.Count);
        Assert.Equal(9, users.Count);
    }

    [Fact]
    public async Task AccountService_ProfileUpdateStatusAndRoleAssignment_WorkProperly()
    {
        await using var env = await TestEnvironment.CreateAsync();
        var pending = await env.UserRepo.FindByEmailAsync("pending@careermanager.local");
        Assert.NotNull(pending);

        var activate = await env.AccountService.UpdateAccountStatusAsync(pending!.Id, AccountStatus.Active);
        Assert.True(activate.Success);
        Assert.Equal(AccountStatus.Active, activate.Data!.Status);

        var roleRes = await env.AccountService.AssignRoleAsync(pending.Id, UserRole.Manager);
        Assert.True(roleRes.Success);
        Assert.Equal(UserRole.Manager, roleRes.Data!.Role);

        var profRes = await env.AccountService.UpdateProfileAsync(pending.Id, "Marc Lefèvre Pro", "Assets/marc.png");
        Assert.True(profRes.Success);
        Assert.Equal("Marc Lefèvre Pro", profRes.Data!.FullName);
        Assert.Equal("Assets/marc.png", profRes.Data.PhotoPath);
    }

    [Fact]
    public async Task ClubAndLeagueCompetition_CrudAndValidation_WorkProperly()
    {
        await using var env = await TestEnvironment.CreateAsync();

        var badLeague = await env.LeagueCompetitionService.CreateLeagueAsync(new SaveLeagueRequest("", "France", 99));
        Assert.False(badLeague.Success);
        Assert.Equal(LeagueCompetitionService.ErrEmptyFields, badLeague.ErrorCode);

        var badTier = await env.LeagueCompetitionService.CreateLeagueAsync(new SaveLeagueRequest("National", "France", 15));
        Assert.False(badTier.Success);
        Assert.Equal(LeagueCompetitionService.ErrInvalidTier, badTier.ErrorCode);

        var leagueRes = await env.LeagueCompetitionService.CreateLeagueAsync(new SaveLeagueRequest("National 1", "France", 3));
        Assert.True(leagueRes.Success);

        var clubRes = await env.ClubService.CreateAsync(new SaveClubRequest("Red Star FC", "France", "Saint-Ouen", leagueRes.Data!.Id));
        Assert.True(clubRes.Success);
        Assert.Equal("National 1", clubRes.Data!.LeagueName);

        var badCompDates = await env.LeagueCompetitionService.CreateCompetitionAsync(new SaveCompetitionRequest(
            "Coupe Test", "2025-2026", CompetitionType.NationalCup, "France", leagueRes.Data.Id,
            StartDate: new DateOnly(2026, 5, 1), EndDate: new DateOnly(2026, 4, 1)));
        Assert.False(badCompDates.Success);
        Assert.Equal(LeagueCompetitionService.ErrInvalidDates, badCompDates.ErrorCode);

        var compRes = await env.LeagueCompetitionService.CreateCompetitionAsync(new SaveCompetitionRequest(
            "Championnat National", "2025-2026", CompetitionType.League, "France", leagueRes.Data.Id,
            StartDate: new DateOnly(2025, 8, 15), EndDate: new DateOnly(2026, 5, 20)));
        Assert.True(compRes.Success);

        var assignRes = await env.LeagueCompetitionService.AssignClubToCompetitionAsync(compRes.Data!.Id, clubRes.Data.Id);
        Assert.True(assignRes.Success);

        var clubComps = await env.LeagueCompetitionService.GetCompetitionsForClubAsync(clubRes.Data.Id);
        Assert.Contains(clubComps, c => c.Id == compRes.Data.Id);
    }
}
