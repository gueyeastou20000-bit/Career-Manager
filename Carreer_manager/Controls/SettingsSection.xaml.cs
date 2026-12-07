using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Markup;

namespace Carreer_manager.Controls
{
    /// <summary>
    /// Carte réutilisable pour regrouper des paramètres sous un titre.
    /// Usage : &lt;controls:SettingsSection Title="Apparence"&gt; ...lignes... &lt;/controls:SettingsSection&gt;
    /// </summary>
    [ContentProperty(Name = nameof(Body))]
    public sealed partial class SettingsSection : UserControl
    {
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(SettingsSection),
                new PropertyMetadata(string.Empty, OnTitleChanged));

        public static readonly DependencyProperty BodyProperty =
            DependencyProperty.Register(nameof(Body), typeof(object), typeof(SettingsSection),
                new PropertyMetadata(null, OnBodyChanged));

        public SettingsSection()
        {
            InitializeComponent();
            RefreshTitle();
        }

        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        public object? Body
        {
            get => GetValue(BodyProperty);
            set => SetValue(BodyProperty, value);
        }

        private static void OnTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((SettingsSection)d).RefreshTitle();

        private static void OnBodyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
            => ((SettingsSection)d).BodyPresenter.Content = e.NewValue;

        private void RefreshTitle()
        {
            TitleBlock.Text = Title ?? string.Empty;
            TitleBlock.Visibility = string.IsNullOrWhiteSpace(Title)
                ? Visibility.Collapsed
                : Visibility.Visible;
        }
    }
}