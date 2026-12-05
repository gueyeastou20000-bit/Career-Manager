using Carreer_manager.Domain.Enums;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Services.Navigation;

public interface INavigationService
{
    UserRole CurrentRole { get; set; }
    void Initialize(Frame frame, NavigationView navigationView);
    void RefreshMenuForRole(UserRole role);
    bool NavigateTo(string routeKey);
    bool GoBack();
}
