using Carreer_manager.Services.Matches;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.UI;

namespace Carreer_manager.Components;

/// <summary>
/// Courbe d'évolution d'un indicateur match après match : valeurs (points reliés),
/// moyenne mobile (pointillés) et moyenne de la période (ligne horizontale).
/// Un match sans donnée laisse un trou dans la courbe au lieu d'être compté comme 0.
/// </summary>
public sealed class PerformanceChart : UserControl
{
    private const double Left = 44;
    private const double Right = 16;
    private const double Top = 16;
    private const double Bottom = 28;

    private static readonly Color ValueColor = ColorHelper.FromArgb(255, 52, 211, 153);
    private static readonly Color TrendColor = ColorHelper.FromArgb(255, 96, 165, 250);
    private static readonly Color GridColor = ColorHelper.FromArgb(50, 255, 255, 255);
    private static readonly Color TextColor = ColorHelper.FromArgb(170, 255, 255, 255);

    private readonly Canvas _canvas = new();
    private PerformanceSeries? _series;

    public PerformanceChart()
    {
        MinHeight = 220;
        Content = _canvas;
        SizeChanged += (_, _) => Draw();
    }

    public void Render(PerformanceSeries? series)
    {
        _series = series;
        Draw();
    }

    private void Draw()
    {
        _canvas.Children.Clear();
        double width = ActualWidth, height = ActualHeight;
        if (width < Left + Right + 20 || height < Top + Bottom + 20) return;

        var points = _series?.Points ?? Array.Empty<PerformancePoint>();
        var values = points.Where(p => p.Value.HasValue).Select(p => p.Value!.Value).ToList();
        if (_series is null || values.Count == 0)
        {
            AddText("Aucune donnée pour cet indicateur.", Left, height / 2 - 10, TextColor, 13);
            return;
        }

        var (min, max) = PerformanceMetricLabels.FixedRange(_series.Metric) ?? (0, Math.Max(1, values.Max() * 1.15));
        double plotW = width - Left - Right, plotH = height - Top - Bottom;
        double X(int i) => points.Count == 1 ? Left + plotW / 2 : Left + plotW * i / (points.Count - 1);
        double Y(double v) => Top + plotH * (1 - (Math.Clamp(v, min, max) - min) / (max - min));

        // Grille et graduations.
        for (int g = 0; g <= 4; g++)
        {
            double v = min + (max - min) * g / 4;
            double y = Y(v);
            AddLine(Left, y, width - Right, y, GridColor, 1);
            AddText(v.ToString(max - min <= 5 ? "0.0" : "0"), 4, y - 9, TextColor, 11);
        }

        // Moyenne de la période.
        if (_series.Average is double average)
        {
            var avgLine = AddLine(Left, Y(average), width - Right, Y(average), TrendColor, 1);
            avgLine.Opacity = 0.5;
            ToolTipService.SetToolTip(avgLine, $"Moyenne : {average:0.##}");
        }

        DrawPolyline(points.Select(p => p.MovingAverage).ToList(), X, Y, TrendColor, dashed: true);
        DrawPolyline(points.Select(p => p.Value).ToList(), X, Y, ValueColor, dashed: false);

        for (int i = 0; i < points.Count; i++)
        {
            if (points[i].Value is not double v) continue;
            var dot = new Ellipse { Width = 9, Height = 9, Fill = new SolidColorBrush(ValueColor) };
            Canvas.SetLeft(dot, X(i) - 4.5);
            Canvas.SetTop(dot, Y(v) - 4.5);
            ToolTipService.SetToolTip(dot,
                $"{points[i].Label}\n{_series.MetricLabel} : {v:0.##}" +
                (points[i].MovingAverage is double m ? $"\nMoyenne mobile ({PerformanceSeries.MovingAverageWindow} matchs) : {m:0.##}" : string.Empty));
            _canvas.Children.Add(dot);
        }

        // Dates sous l'axe : première, dernière et quelques intermédiaires.
        int step = Math.Max(1, (int)Math.Ceiling(points.Count / Math.Max(1, plotW / 90)));
        for (int i = 0; i < points.Count; i += step)
            AddText(points[i].Date.ToString("dd/MM/yy"), X(i) - 22, height - Bottom + 6, TextColor, 11);
    }

    private void DrawPolyline(IReadOnlyList<double?> values, Func<int, double> x, Func<double, double> y, Color color, bool dashed)
    {
        Polyline? current = null;
        for (int i = 0; i < values.Count; i++)
        {
            if (values[i] is not double v)
            {
                current = null; // trou : donnée indisponible
                continue;
            }
            if (current is null)
            {
                current = new Polyline { Stroke = new SolidColorBrush(color), StrokeThickness = dashed ? 1.5 : 2.5 };
                if (dashed) current.StrokeDashArray = new DoubleCollection { 4, 3 };
                _canvas.Children.Add(current);
            }
            current.Points.Add(new Windows.Foundation.Point(x(i), y(v)));
        }
    }

    private Line AddLine(double x1, double y1, double x2, double y2, Color color, double thickness)
    {
        var line = new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = new SolidColorBrush(color), StrokeThickness = thickness };
        _canvas.Children.Add(line);
        return line;
    }

    private void AddText(string text, double x, double y, Color color, double size)
    {
        var block = new TextBlock { Text = text, FontSize = size, Foreground = new SolidColorBrush(color) };
        Canvas.SetLeft(block, x);
        Canvas.SetTop(block, y);
        _canvas.Children.Add(block);
    }
}
