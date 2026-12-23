using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using PCPulse.ProgressiveDay;
using Windows.Foundation;

namespace PCPulse.Settings;

/// <summary>
/// Draws a <see cref="SchedulePreview"/>: the scale of the day's hours, its 48 half-hour blocks,
/// and under them the flags at the shift's start and end.
/// </summary>
internal sealed class SchedulePreviewView : Canvas
{
    private const double ScaleHeight = 22;
    private const double BlocksTop = ScaleHeight + 3;
    private const double BlocksHeight = 26;
    private const double FlagsTop = BlocksTop + BlocksHeight + 2;

    private SchedulePreview? _preview;

    public SchedulePreviewView()
    {
        Height = FlagsTop + 22;
        SizeChanged += (_, _) => Draw();
        ActualThemeChanged += (_, _) => Draw();
        AutomationProperties.SetAccessibilityView(this, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
    }

    public void Show(SchedulePreview preview)
    {
        _preview = preview;
        Draw();
    }

    private void Draw()
    {
        Children.Clear();
        var width = ActualWidth;
        if (_preview is not { } preview || width <= 0)
        {
            return;
        }

        var palette = PanelPalette.For(ActualTheme == ElementTheme.Light);
        foreach (var tick in preview.Ticks)
        {
            Place(
                new Rectangle { Width = 1, Height = tick.Height, Fill = palette.Scale(tick.InShift ? ScaleColor.Tick : ScaleColor.TickPast) },
                Math.Round(tick.Position * width) - 0.5,
                ScaleHeight - tick.Height);
        }

        // Every hour's number where there is room for them, or else every second one.
        var step = width / 24 < 24 ? 2 : 1;
        for (var index = 0; index < preview.Labels.Count; index += step)
        {
            var label = preview.Labels[index];
            PlaceText(label.Text, 11, palette.Scale(label.InShift ? ScaleColor.Label : ScaleColor.LabelPast), label.Position * width, -1, FlagAlign.Centre);
        }

        var blockWidth = width / preview.Blocks.Count;
        // Half the width of the dashboard's stripes, which are drawn at twice this size.
        const double Stripe = 3;
        var stripes = palette.Stripes(BlockKind.BreakPassed);
        for (var index = 0; index < preview.Blocks.Count; index++)
        {
            var block = preview.Blocks[index];
            var face = new Border
            {
                Width = Math.Max(1, blockWidth - 2),
                Height = BlocksHeight,
                CornerRadius = new CornerRadius(2),
                Background = block.Kind switch
                {
                    PreviewBlockKind.Work => palette.Progress(block.Color),
                    PreviewBlockKind.Break => stripes.Gap,
                    _ => palette.BlockOff,
                },
            };
            if (block.Kind == PreviewBlockKind.Break)
            {
                face.Child = new Microsoft.UI.Xaml.Shapes.Path
                {
                    Data = StripeShapes.Diagonal(face.Width, face.Height, Stripe),
                    Stroke = stripes.Stripe,
                    StrokeThickness = Stripe,
                };
            }

            Place(face, (index * blockWidth) + 1, BlocksTop);
        }

        foreach (var flag in preview.Flags)
        {
            var x = flag.Position * width;
            Place(new Rectangle { Width = 2, Height = 5, Fill = palette.Shift }, x - 1, FlagsTop);
            PlaceText(flag.Text, 12, palette.Shift, x, FlagsTop + 5, flag.Align, bold: true);
        }
    }

    private void Place(FrameworkElement element, double left, double top)
    {
        SetLeft(element, left);
        SetTop(element, top);
        Children.Add(element);
    }

    private void PlaceText(string text, double size, Brush brush, double x, double top, FlagAlign align, bool bold = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = bold ? FontWeights.Bold : FontWeights.SemiBold,
            Foreground = brush,
        };
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = block.DesiredSize.Width;
        Place(block, align switch { FlagAlign.Left => x - 1, FlagAlign.Right => x - width + 1, _ => x - (width / 2) }, top);
    }
}
