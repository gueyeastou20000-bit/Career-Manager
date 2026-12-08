
using Carreer_manager.Enums;
using Carreer_manager.Pages;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Services.Navigation;

public sealed class NavigationService : INavigationService
{
    private readonly IReadOnlyDictionary<string, Type> _routeMap;
    private Frame? _frame;
    private NavigationView? _navigationView;
    private bool _isUpdatingMenu;

    public NavigationService(
        IReadOnlyDictionary<string, Type>? routeMap = null)
    {
        _routeMap = routeMap ??
            new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
            {
                ["Home"] = typeof(HomePage),
                ["Settings"] = typeof(SettingsPage),
                ["Players"] = typeof(PlayersPage),
                ["Matches"] = typeof(MatchesPage),
                ["PerformanceHistory"] = typeof(PerformanceHistoryPage),
                ["PitchMap"] = typeof(PitchMapPage),
                ["Reports"] = typeof(ScoutReportsPage),
                ["ScoutAssistant"] = typeof(PlaceholderPage),
                ["ManagerAssistant"] = typeof(ManagerAssistantPage),
                ["MyProfile"] = typeof(MyProfilePage),
                ["MyStats"] = typeof(PerformanceHistoryPage),
                ["AuditTickets"] = typeof(AuditTicketsPage),
                ["UsersRoles"] = typeof(UsersRolesPage),
                ["AdminAssistant"] = typeof(PlaceholderPage),
                ["CompetitionAnalysis"] = typeof(CompetitionAnalysisPage),
                ["Videos"] = typeof(VideoLibraryPage),
                ["MyContent"] = typeof(MyContentPage),
                ["Moderation"] = typeof(ModerationPage)
            };
    }

    public UserRole CurrentRole { get; set; } = UserRole.Scout;

    public void Initialize(Frame frame, NavigationView navigationView)
    {
        _frame = frame;
        _navigationView = navigationView;

        RefreshMenuForRole(CurrentRole);
        NavigateTo("Home");
    }

    public void RefreshMenuForRole(UserRole role)
    {
        CurrentRole = role;

        if (_navigationView is null)
            return;

        _isUpdatingMenu = true;

        try
        {
            _navigationView.MenuItems.Clear();

            string? currentSection = null;

            foreach (AppRoute route in NavigationCatalog.GetRoutesForRole(role))
            {
                if (route.Key == "Settings")
                    continue;

                if (currentSection != route.Section)
                {
                    currentSection = route.Section;

                    _navigationView.MenuItems.Add(
                        new NavigationViewItemHeader
                        {
                            Content = GetSectionTitle(currentSection)
                        });
                }

                _navigationView.MenuItems.Add(
                    new NavigationViewItem
                    {
                        Content = route.Title,
                        Tag = route.Key,
                        Icon = new FontIcon
                        {
                            Glyph = route.Glyph
                        }
                    });
            }
        }
        finally
        {
            _isUpdatingMenu = false;
        }
    }

    public void ClearMenu()
    {
        if (_navigationView is null)
            return;

        _navigationView.MenuItems.Clear();
        _navigationView.SelectedItem = null;
        _frame?.Content = null;
    }

    public bool NavigateTo(string routeKey)
    {
        if (_frame is null || _isUpdatingMenu)
            return false;

        AppRoute? route = NavigationCatalog.AllRoutes
            .FirstOrDefault(r =>
                string.Equals(
                    r.Key,
                    routeKey,
                    StringComparison.OrdinalIgnoreCase));

        if (route is null || !route.IsAccessibleTo(CurrentRole))
            return false;

        if (!_routeMap.TryGetValue(route.Key, out Type? pageType))
            return false;

        // ClearMenu() vide _frame.Content sans réinitialiser CurrentSourcePageType :
        // sans le test sur Content, la page d'accueil restait blanche après connexion.
        if (_frame.Content is not null &&
            _frame.CurrentSourcePageType == pageType &&
            pageType != typeof(PlaceholderPage))
            return true;

        return _frame.Navigate(pageType, route.Key);
    }

    public bool GoBack()
    {
        if (_frame is not null && _frame.CanGoBack)
        {
            _frame.GoBack();
            return true;
        }

        return false;
    }

    private static string GetSectionTitle(string section)
    {
        return section switch
        {
            "General" => "GÉNÉRAL",
            "Scouting" => "SCOUTING & ANALYSE",
            "PlayerPortal" => "ESPACE JOUEUR",
            "Admin" => "ADMINISTRATION",
            _ => section.ToUpperInvariant()
        };
    }
}
