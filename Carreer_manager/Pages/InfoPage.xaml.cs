using System.Reflection;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Pages;

public sealed partial class InfoPage : Page
{
    public InfoPage()
    {
        InitializeComponent();

        var version = Assembly.GetExecutingAssembly().GetName().Version;
        VersionText.Text = version is null
            ? "Version 1.0"
            : $"Version {version.Major}.{version.Minor}.{version.Build}";
    }
}