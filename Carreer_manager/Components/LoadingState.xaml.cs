using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Carreer_manager.Components;

public sealed partial class LoadingState : UserControl
{
    public LoadingState()
    {
        InitializeComponent();
    }

    public string Message { get => (string)GetValue(MessageProperty); set => SetValue(MessageProperty, value); }
    public static readonly DependencyProperty MessageProperty =
        DependencyProperty.Register(nameof(Message), typeof(string), typeof(LoadingState), new PropertyMetadata("Chargement..."));
}