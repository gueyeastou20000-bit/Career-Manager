using Carreer_manager.Enums;
using Carreer_manager.Services.Matches;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;

namespace Carreer_manager.Components;

/// <summary>
/// Représentation graphique du terrain : lignes, formations, actions et événements.
/// Coordonnées d'entrée de 0 à 100 (repère affiché : domicile attaque vers la droite).
/// Pour ajouter une analyse (heatmap, réseau de passes…), ajouter une couche dessinée
/// dans <see cref="Render"/> à partir de nouvelles données de <see cref="MatchPitchData"/>.
/// </summary>
public sealed partial class PitchView : UserControl
{
    private const double W = 1050;
    private const double H = 680;
    private const double M = 10; // pixels par mètre

    private static readonly Color HomeColor = ColorHelper.FromArgb(255, 52, 211, 153);
    private static readonly Color AwayColor = ColorHelper.FromArgb(255, 96, 165, 250);
    private static readonly Color LineColor = ColorHelper.FromArgb(160, 255, 255, 255);

    public PitchView()
    {
        InitializeComponent();
        DrawPitch();
    }

    /// <summary>Clic sur le terrain, en coordonnées 0 à 100 du repère affiché.</summary>
    public event EventHandler<Point>? PitchClicked;

    public void Render(MatchPitchData data, PitchLayers layers, TeamSide? onlySide = null)
    {
        DrawPitch();

        bool Visible(TeamSide side) => onlySide is null || onlySide == side;

        foreach (var action in data.Actions.Where(a => Visible(a.Side) && layers.HasFlag(MatchPitchLabels.Layer(a.Source.Type))))
            DrawAction(action);

        if (layers.HasFlag(PitchLayers.Formations))
        {
            foreach (var player in data.Players.Where(p => Visible(p.Side)))
                DrawPlayer(player);
        }

        if (layers.HasFlag(PitchLayers.MatchEvents))
        {
            foreach (var marker in data.Events.Where(e => e.Entry.Event.Side is null || Visible(e.Entry.Event.Side.Value)))
                DrawEventMarker(marker);
        }
    }

    private static double PX(double x) => x / 100 * W;
    private static double PY(double y) => y / 100 * H;

    private void DrawPitch()
    {
        PitchCanvas.Children.Clear();
        PitchCanvas.Background = new SolidColorBrush(ColorHelper.FromArgb(255, 21, 83, 52));
        PitchCanvas.PointerPressed -= OnPointerPressed;
        PitchCanvas.PointerPressed += OnPointerPressed;

        // Bandes de tonte.
        for (int i = 0; i < 10; i += 2)
            Add(new Rectangle { Width = W / 10, Height = H, Fill = new SolidColorBrush(ColorHelper.FromArgb(255, 25, 92, 58)) }, i * W / 10, 0);

        var stroke = new SolidColorBrush(LineColor);
        Rect(stroke, 0, 0, W, H);
        Line(stroke, W / 2, 0, W / 2, H);
        Circle(stroke, W / 2, H / 2, 9.15 * M, false);
        Circle(stroke, W / 2, H / 2, 0.4 * M, true);

        foreach (bool left in new[] { true, false })
        {
            double x0 = left ? 0 : W;
            double dir = left ? 1 : -1;
            // Surface de réparation 16,5 x 40,3 m, surface de but 5,5 x 18,3 m, but 7,32 m.
            Rect(stroke, left ? 0 : W - 16.5 * M, H / 2 - 20.15 * M, 16.5 * M, 40.3 * M);
            Rect(stroke, left ? 0 : W - 5.5 * M, H / 2 - 9.15 * M, 5.5 * M, 18.3 * M);
            Rect(stroke, left ? -1.5 * M : W, H / 2 - 3.66 * M, 1.5 * M, 7.32 * M);
            Circle(stroke, x0 + dir * 11 * M, H / 2, 0.4 * M, true);
        }
    }

    private void DrawPlayer(PitchPlayer player)
    {
        var color = player.Side == TeamSide.Home ? HomeColor : AwayColor;
        const double size = 34;
        var token = new Grid { Width = size, Height = size };
        token.Children.Add(new Ellipse { Fill = new SolidColorBrush(color), Stroke = new SolidColorBrush(Colors.White), StrokeThickness = 2 });
        token.Children.Add(new TextBlock
        {
            Text = player.Label,
            FontSize = 13,
            FontWeight = Microsoft.UI.Text.FontWeights.Bold,
            Foreground = new SolidColorBrush(ColorHelper.FromArgb(255, 15, 23, 42)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        });
        ToolTipService.SetToolTip(token, $"{player.Name} · {player.Position}");
        Add(token, PX(player.X) - size / 2, PY(player.Y) - size / 2);

        var name = new TextBlock
        {
            Text = ShortName(player.Name),
            FontSize = 12,
            Foreground = new SolidColorBrush(Colors.White),
            Width = 110,
            TextAlignment = TextAlignment.Center
        };
        Add(name, PX(player.X) - 55, PY(player.Y) + size / 2);
    }

    private void DrawAction(PitchAction action)
    {
        var color = action.Source.Type switch
        {
            EventType.Shot when action.Source.IsSuccessful == true => ColorHelper.FromArgb(255, 250, 204, 21),
            EventType.Shot => ColorHelper.FromArgb(255, 248, 113, 113),
            EventType.KeyPass => ColorHelper.FromArgb(255, 192, 132, 252),
            _ => action.Side == TeamSide.Home ? HomeColor : AwayColor
        };
        var brush = new SolidColorBrush(color);

        var line = new Line
        {
            X1 = PX(action.StartX), Y1 = PY(action.StartY), X2 = PX(action.EndX), Y2 = PY(action.EndY),
            Stroke = brush, StrokeThickness = action.Source.Type == EventType.Shot ? 3 : 2,
            StrokeDashArray = action.Source.Type == EventType.Shot ? null : new DoubleCollection { 4, 3 }
        };
        ToolTipService.SetToolTip(line, action.Description);
        PitchCanvas.Children.Add(line);

        // Taille du point de départ proportionnelle au xG pour les tirs.
        double radius = action.Source.Type == EventType.Shot ? 6 + 20 * (action.Source.ExpectedGoals ?? 0.1) : 5;
        var dot = new Ellipse { Width = radius * 2, Height = radius * 2, Fill = brush, Stroke = new SolidColorBrush(Colors.White), StrokeThickness = 1 };
        ToolTipService.SetToolTip(dot, action.Description);
        Add(dot, PX(action.StartX) - radius, PY(action.StartY) - radius);
    }

    private void DrawEventMarker(PitchEventMarker marker)
    {
        var badge = new Border
        {
            Width = 30, Height = 30, CornerRadius = new CornerRadius(6),
            Background = new SolidColorBrush(ColorHelper.FromArgb(230, 15, 23, 42)),
            BorderBrush = MatchTimelinePanel.EventBrush(marker.Entry.Event.Type), BorderThickness = new Thickness(2),
            Child = new FontIcon { Glyph = marker.Entry.Glyph, FontSize = 14, Foreground = MatchTimelinePanel.EventBrush(marker.Entry.Event.Type) }
        };
        ToolTipService.SetToolTip(badge, $"{marker.Entry.Minute} {marker.Entry.Title} · {marker.Entry.Detail}");
        Add(badge, PX(marker.X) - 15, PY(marker.Y) - 15);
    }

    private void OnPointerPressed(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        var p = e.GetCurrentPoint(PitchCanvas).Position;
        PitchClicked?.Invoke(this, new Point(Math.Clamp(p.X / W * 100, 0, 100), Math.Clamp(p.Y / H * 100, 0, 100)));
    }

    private static string ShortName(string name)
    {
        var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 ? parts[^1] : name;
    }

    private void Add(UIElement element, double left, double top)
    {
        Canvas.SetLeft(element, left);
        Canvas.SetTop(element, top);
        PitchCanvas.Children.Add(element);
    }

    private void Rect(Brush stroke, double x, double y, double w, double h) =>
        Add(new Rectangle { Width = w, Height = h, Stroke = stroke, StrokeThickness = 2 }, x, y);

    private void Line(Brush stroke, double x1, double y1, double x2, double y2) =>
        PitchCanvas.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = stroke, StrokeThickness = 2 });

    private void Circle(Brush stroke, double cx, double cy, double r, bool filled) =>
        Add(new Ellipse { Width = r * 2, Height = r * 2, Stroke = stroke, StrokeThickness = 2, Fill = filled ? stroke : null }, cx - r, cy - r);
}
