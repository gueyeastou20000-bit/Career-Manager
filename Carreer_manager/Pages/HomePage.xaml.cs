using Carreer_manager.Contracts;
using Carreer_manager.Services.Navigation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;

namespace Carreer_manager.Pages;

public sealed partial class HomePage : Page
{
    private readonly IIdentityAccessService _identity;
    private readonly IClubService _clubs;
    private readonly ILeagueCompetitionService _leaguesCompetitions;
    private readonly INavigationService _navigation;

    public HomePage()
    {
        InitializeComponent();
        _identity = App.Services.GetRequiredService<IIdentityAccessService>();
        _clubs = App.Services.GetRequiredService<IClubService>();
        _leaguesCompetitions = App.Services.GetRequiredService<ILeagueCompetitionService>();
        _navigation = App.Services.GetRequiredService<INavigationService>();
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await LoadDashboardAsync();
    }

    private async Task LoadDashboardAsync()
    {
        LoadingRing.IsActive = true;
        LoadingRing.Visibility = Visibility.Visible;

        try
        {
            var ctx = await _identity.GetCurrentContextAsync();
            var leagues = await _leaguesCompetitions.GetLeaguesAsync();
            var clubs = await _clubs.GetAllAsync();
            var competitions = await _leaguesCompetitions.GetCompetitionsAsync();

            LeaguesCountText.Text = leagues.Count.ToString();
            ClubsCountText.Text = clubs.Count.ToString();
            CompetitionsCountText.Text = competitions.Count.ToString();

            if (ctx.CanAccess)
            {
                WelcomeTitle.Text = $"Bonjour, {ctx.FullName}";
                WelcomeSubtitle.Text = $"Rôle réel : {ctx.Role} · Statut : {ctx.AccountStatus} · Session expire à {ctx.SessionExpiresAt?.ToLocalTime():HH:mm}";
                ScopeBadgeText.Text = ctx.HasGlobalScope
                    ? "Global (Admin)"
                    : $"{ctx.AttachedClubIds.Count} club(s) / {ctx.AccessibleCompetitionIds.Count} comp.";

                IdentitySummaryText.Text =
                    $"UserId : {ctx.UserId}\n" +
                    $"Email : {ctx.Email}\n" +
                    $"OrganisationId : {(ctx.OrganizationId?.ToString() ?? "Aucune")}\n" +
                    $"LinkedPlayerId : {(ctx.LinkedPlayerId?.ToString() ?? "Aucun")}\n" +
                    $"Ligues accessibles : {ctx.AccessibleLeagueIds.Count} · Compétitions accessibles : {ctx.AccessibleCompetitionIds.Count}";

                PermissionsSummaryText.Text = $"Permissions accordées : {string.Join(", ", ctx.Permissions)}";
            }
            else
            {
                ScopeBadgeText.Text = ctx.StatusCode.ToString();
                IdentitySummaryText.Text = ctx.StatusMessage ?? "Session non authentifiée.";
                PermissionsSummaryText.Text = string.Empty;
            }
        }
        finally
        {
            LoadingRing.IsActive = false;
            LoadingRing.Visibility = Visibility.Collapsed;
        }
    }

    private void GoProfile_Click(object sender, RoutedEventArgs e) => _navigation.NavigateTo("Profile");
    private void GoSessions_Click(object sender, RoutedEventArgs e) => _navigation.NavigateTo("Sessions");
    private void GoClubs_Click(object sender, RoutedEventArgs e) => _navigation.NavigateTo("Clubs");
    private void GoCompetitions_Click(object sender, RoutedEventArgs e) => _navigation.NavigateTo("Competitions");
}
