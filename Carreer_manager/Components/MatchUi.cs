using Carreer_manager.Enums;
using Carreer_manager.Services.Matches;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Carreer_manager.Services.Media;

namespace Carreer_manager.Components;

/// <summary>
/// Aides d'affichage partagées par les écrans du module matchs.
/// </summary>
public static class MatchUi
{
    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];

    /// <summary>Couleur du badge de statut (utilisable en x:Bind).</summary>
    public static Brush StatusBrush(MatchStatus status) => status switch
    {
        MatchStatus.Live => Brush("CM.SuccessBrush"),
        MatchStatus.Finished => Brush("CM.InfoBrush"),
        MatchStatus.Postponed => Brush("CM.WarningBrush"),
        MatchStatus.Cancelled => Brush("CM.DangerBrush"),
        _ => Brush("CM.TextSecondaryBrush")
    };

    public static string StatusLabel(MatchStatus status) => MatchLabels.Status(status);

    /// <summary>
    /// Logo du club si le fichier existe, sinon pastille avec l'initiale.
    /// </summary>
    public static FrameworkElement CreateLogo(string? logoPath, string name, double size)
    {
        try
        {
            var image = new Image
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Source = EntityImageSource.Club(logoPath)
            };
            bool fallbackApplied = false;
            image.ImageFailed += (_, _) =>
            {
                if (fallbackApplied) return;
                fallbackApplied = true;
                image.Source = EntityImageSource.Club(null);
            };
            return image;
        }
        catch
        {
            return new Border
            {
                Width = size,
                Height = size,
                CornerRadius = new CornerRadius(size / 2),
                Background = Brush("CM.SurfaceBrush"),
                BorderBrush = Brush("CM.BorderBrush"),
                BorderThickness = new Thickness(1),
                Child = new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(name) ? "?" : name.Trim()[..1].ToUpperInvariant(),
                    FontSize = size * 0.42,
                    FontWeight = Microsoft.UI.Text.FontWeights.Bold,
                    Foreground = Brush("CM.LightGreenBrush"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
        }
    }

    /// <summary>Champ de formulaire : libellé au-dessus du contrôle.</summary>
    public static StackPanel Field(string label, FrameworkElement control)
    {
        control.HorizontalAlignment = HorizontalAlignment.Stretch;
        var panel = new StackPanel { Spacing = 4 };
        panel.Children.Add(new TextBlock { Text = label, FontSize = 12, Foreground = Brush("CM.TextSecondaryBrush") });
        panel.Children.Add(control);
        return panel;
    }

    /// <summary>Grille de champs sur deux colonnes.</summary>
    public static Grid TwoColumns(params FrameworkElement[] fields)
    {
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (int i = 0; i < fields.Length; i++)
        {
            if (i % 2 == 0)
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(fields[i], i / 2);
            Grid.SetColumn(fields[i], i % 2);
            grid.Children.Add(fields[i]);
        }
        return grid;
    }

    public static TextBlock ErrorText() => new()
    {
        Foreground = Brush("CM.DangerBrush"),
        TextWrapping = TextWrapping.Wrap,
        Visibility = Visibility.Collapsed
    };

    public static void ShowErrors(TextBlock target, IEnumerable<string> errors)
    {
        target.Text = string.Join(Environment.NewLine, errors.Select(e => "• " + e));
        target.Visibility = string.IsNullOrEmpty(target.Text) ? Visibility.Collapsed : Visibility.Visible;
    }

    public static NumberBox IntBox(int? value, int min, int max) => new()
    {
        Value = value ?? double.NaN,
        Minimum = min,
        Maximum = max,
        SmallChange = 1,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact
    };

    public static NumberBox DecimalBox(double? value, double min, double max, double step) => new()
    {
        Value = value ?? double.NaN,
        Minimum = min,
        Maximum = max,
        SmallChange = step,
        SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        NumberFormatter = new Windows.Globalization.NumberFormatting.DecimalFormatter
        {
            FractionDigits = 1,
            IntegerDigits = 1,
            NumberRounder = new Windows.Globalization.NumberFormatting.IncrementNumberRounder { Increment = step }
        }
    };

    public static int? ReadInt(NumberBox box) => double.IsNaN(box.Value) ? null : (int)Math.Round(box.Value);

    public static double? ReadDouble(NumberBox box) => double.IsNaN(box.Value) ? null : box.Value;

    public static ContentDialog Dialog(XamlRoot root, string title, UIElement content, string primary = "Enregistrer") => new()
    {
        XamlRoot = root,
        RequestedTheme = ElementTheme.Dark,
        Title = title,
        Content = new ScrollViewer { Content = content, MaxHeight = 560, Padding = new Thickness(0, 0, 12, 0) },
        PrimaryButtonText = primary,
        CloseButtonText = "Annuler",
        DefaultButton = ContentDialogButton.Primary
    };

    /// <summary>Affiche une erreur métier ou technique dans une boîte modale.</summary>
    public static async Task ShowErrorAsync(XamlRoot root, Exception exception)
    {
        string message = exception switch
        {
            MatchValidationException validation => string.Join(Environment.NewLine, validation.Errors.Select(e => "• " + e)),
            KeyNotFoundException => "L'élément demandé n'existe plus.",
            Microsoft.Data.Sqlite.SqliteException => "L'enregistrement a été refusé par la base de données (contrainte d'intégrité).",
            _ => exception.Message
        };

        var dialog = new ContentDialog
        {
            XamlRoot = root,
            RequestedTheme = ElementTheme.Dark,
            Title = "Opération impossible",
            Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
            CloseButtonText = "Fermer"
        };
        await dialog.ShowAsync();
    }
}
