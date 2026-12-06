using Carreer_manager.Domain.Enums;
using Carreer_manager.Pages;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Services.Navigation;

public sealed class NavigationService : INavigationService
{
    private readonly IReadOnlyDictionary<string, Type> _routeMap;
    private Frame? _frame;
    private NavigationView? _navigationView;
    private bool _isUpdatingMenu;

    public NavigationService(IReadOnlyDictionary<string, Type>? routeMap = null)
    {
        _routeMap = routeMap ?? new Dictionary<string, Type>(StringComparer.OrdinalIgnoreCase)
        {
            ["Home"] = typeof(HomePage),
            ["Profile"] = typeof(ProfilePage),
            ["Sessions"] = typeof(SessionsPage),
            ["Clubs"] = typeof(ClubsPage),
            ["Competitions"] = typeof(CompetitionsPage),
            ["UsersRoles"] = typeof(UsersAdminPage),
            ["Settings"] = typeof(SettingsPage),
            ["About"] = typeof(AboutPage)
        };
    }

    public UserRole CurrentRole { get; set; } = UserRole.Player;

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
        {
            return;
        }

        _isUpdatingMenu = true;
        try
        {
            _navigationView.MenuItems.Clear();

            foreach (AppRoute route in NavigationCatalog.GetRoutesForRole(role))
            {
                if (string.Equals(route.Key, "Settings", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var item = new NavigationViewItem
                {
                    Content = route.Title,
                    Tag = route.Key,
                    Icon = new FontIcon { Glyph = route.Glyph }
                };

                _navigationView.MenuItems.Add(item);
            }
        }
        finally
        {
            _isUpdatingMenu = false;
        }
    }

    public bool NavigateTo(string routeKey)
    {
        if (_frame is null || _isUpdatingMenu)
        {
            return false;
        }

        AppRoute? route = NavigationCatalog.AllRoutes
            .FirstOrDefault(r => string.Equals(r.Key, routeKey, StringComparison.OrdinalIgnoreCase));

        if (route is null || !route.IsAccessibleTo(CurrentRole))
        {
            return false;
        }

        if (!_routeMap.TryGetValue(route.Key, out Type? pageType))
        {
            return false;
        }

        if (_frame.CurrentSourcePageType == pageType)
        {
            return true;
        }

        return _frame.Navigate(pageType);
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
}
