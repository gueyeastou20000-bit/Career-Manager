using Carreer_manager.Enums;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Services.Navigation;

public interface INavigationService
{
    UserRole CurrentRole { get; set; }
    void Initialize(Frame frame, NavigationView navigationView);
    void RefreshMenuForRole(UserRole role);
    void ClearMenu();
    bool NavigateTo(string routeKey);
    bool GoBack();
}
