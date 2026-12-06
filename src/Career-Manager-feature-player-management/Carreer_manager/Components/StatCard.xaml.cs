using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

namespace Carreer_manager.Components;

public sealed partial class StatCard : UserControl
{
    public StatCard()
    {
        InitializeComponent();
    }

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

    public string Value { get => (string)GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(nameof(Value), typeof(string), typeof(StatCard), new PropertyMetadata("0"));

    public string Trend { get => (string)GetValue(TrendProperty); set => SetValue(TrendProperty, value); }
    public static readonly DependencyProperty TrendProperty =
        DependencyProperty.Register(nameof(Trend), typeof(string), typeof(StatCard), new PropertyMetadata(string.Empty));

    public string Glyph { get => (string)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public static readonly DependencyProperty GlyphProperty =
        DependencyProperty.Register(nameof(Glyph), typeof(string), typeof(StatCard), new PropertyMetadata("\uE946"));

    public Brush? IconBrush { get => (Brush?)GetValue(IconBrushProperty); set => SetValue(IconBrushProperty, value); }
    public static readonly DependencyProperty IconBrushProperty =
        DependencyProperty.Register(nameof(IconBrush), typeof(Brush), typeof(StatCard), new PropertyMetadata(null));

    public Brush? LineBrush { get => (Brush?)GetValue(LineBrushProperty); set => SetValue(LineBrushProperty, value); }
    public static readonly DependencyProperty LineBrushProperty =
        DependencyProperty.Register(nameof(LineBrush), typeof(Brush), typeof(StatCard), new PropertyMetadata(null));

    // Mini-courbe : "x,y x,y x,y" (ex. "0,28 12,22 25,25 38,12")
    public string SparklinePoints { get => (string)GetValue(SparklinePointsProperty); set => SetValue(SparklinePointsProperty, value); }
    public static readonly DependencyProperty SparklinePointsProperty =
        DependencyProperty.Register(nameof(SparklinePoints), typeof(string), typeof(StatCard),
            new PropertyMetadata(string.Empty, OnSparklineChanged));

    private static void OnSparklineChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var card = (StatCard)d;
        var points = new PointCollection();

        if (e.NewValue is string text)
        {
            foreach (var pair in text.Split(' ', System.StringSplitOptions.RemoveEmptyEntries))
            {
                var xy = pair.Split(',');
                if (xy.Length == 2
                    && double.TryParse(xy[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
                    && double.TryParse(xy[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y))
                {
                    points.Add(new Point(x, y));
                }
            }
        }

        card.Spark.Points = points;
    }
}