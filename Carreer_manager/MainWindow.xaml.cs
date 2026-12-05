using System;
using Carreer_manager.Navigation;
using Carreer_manager.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace Carreer_manager;

public sealed partial class MainWindow : Window
{
    private NavRole _role = NavRole.Manager; // Rôle de démonstration
    private readonly DispatcherTimer _toastTimer = new() { Interval = TimeSpan.FromSeconds(4) };

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        ApplyCaptionButtonColors();

        UiNotifications.Requested += ShowToast;
        _toastTimer.Tick += (_, _) =>
        {
            ToastBar.IsOpen = false;
            _toastTimer.Stop();
        };
        Closed += (_, _) => UiNotifications.Requested -= ShowToast;

        BuildMenu();
    }

    // Point d'intégration : après la connexion, le membre 3 appelle SetRole(...)
    public void SetRole(NavRole role)
    {
        _role = role;
        BuildMenu();
    }

    private void ShowToast(string title, string message, NotificationKind kind)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            ToastBar.Title = title;
            ToastBar.Message = message;
            ToastBar.Severity = kind switch
            {
                NotificationKind.Success => InfoBarSeverity.Success,
                NotificationKind.Warning => InfoBarSeverity.Warning,
                NotificationKind.Error => InfoBarSeverity.Error,
                _ => InfoBarSeverity.Informational
            };
            ToastBar.IsOpen = true;

            _toastTimer.Stop();
            _toastTimer.Start();
        });
    }

    private void BuildMenu()
    {
        NavView.MenuItems.Clear();
        NavView.FooterMenuItems.Clear();

        foreach (var item in NavigationCatalog.ItemsFor(_role, footer: false))
        {
            NavView.MenuItems.Add(CreateItem(item));
        }

        foreach (var item in NavigationCatalog.ItemsFor(_role, footer: true))
        {
            NavView.FooterMenuItems.Add(CreateItem(item));
        }

        if (NavView.MenuItems.Count > 0)
        {
            NavView.SelectedItem = NavView.MenuItems[0];
        }
    }

    private static NavigationViewItem CreateItem(NavItemDef def) => new()
    {
        Content = def.Title,
        Tag = def.Tag,
        Icon = new FontIcon { Glyph = def.Glyph }
    };

    private void NavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItemContainer?.Tag is string tag)
        {
            NavigateTo(tag);
        }
    }

    private void NavigateTo(string tag)
    {
        var item = NavigationCatalog.Find(tag);
        if (item is null || !NavigationCatalog.IsAllowed(tag, _role))
        {
            return; // Page inconnue ou non autorisée pour ce rôle
        }

        PageTitleText.Text = item.Title;
        NavFrame.Navigate(item.PageType, item.Title);
    }

    private void ApplyCaptionButtonColors()
    {
        var titleBar = AppWindow.TitleBar;
        var transparent = Color.FromArgb(0, 0, 0, 0);

        titleBar.ButtonBackgroundColor = transparent;
        titleBar.ButtonInactiveBackgroundColor = transparent;
        titleBar.ButtonForegroundColor = Colors.White;
        titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 154, 163, 159);
        titleBar.ButtonHoverBackgroundColor = Color.FromArgb(60, 255, 255, 255);
        titleBar.ButtonHoverForegroundColor = Colors.White;
        titleBar.ButtonPressedBackgroundColor = Color.FromArgb(100, 255, 255, 255);
        titleBar.ButtonPressedForegroundColor = Colors.White;
    }
}