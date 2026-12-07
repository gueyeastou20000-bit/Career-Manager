using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Carreer_manager.Controls
{
    /// <summary>
    /// Ligne de paramètre réutilisable : titre, description et contrôle à droite.
    /// Usage : &lt;controls:SettingsRow Title="Thème" Description="..."&gt; ...contrôle... &lt;/controls:SettingsRow&gt;
    /// </summary>
    [ContentProperty(Name = nameof(RowControl))]
    public sealed partial class SettingsRow : UserControl
    {
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(SettingsRow),
                new PropertyMetadata(string.Empty, OnTextChanged));

        public static readonly DependencyProperty DescriptionProperty =
            DependencyProperty.Register(nameof(Description), typeof(string), typeof(SettingsRow),
                new PropertyMetadata(string.Empty, OnTextChanged));

        public static readonly DependencyProperty RowControlProperty =
            DependencyProperty.Register(nameof(RowControl), typeof(object), typeof(SettingsRow),
                new PropertyMetadata(null, OnRowControlChanged));

        public SettingsRow()
        {
            InitializeComponent();
            Refresh();
        }

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public string Description
        {
            get => (string)GetValue(DescriptionProperty);
            set => SetValue(DescriptionProperty, value);
        }

        public object? RowControl
        {
            get => GetValue(RowControlProperty);
            set => SetValue(RowControlProperty, value);
        }

        private static void OnTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((SettingsRow)d).Refresh();

        private static void OnRowControlChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((SettingsRow)d).ControlPresenter.Content = e.NewValue;

        private void Refresh()
        {
            TitleBlock.Text = Title ?? string.Empty;
            DescriptionBlock.Text = Description ?? string.Empty;
            DescriptionBlock.Visibility = string.IsNullOrWhiteSpace(Description)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }
    }
}