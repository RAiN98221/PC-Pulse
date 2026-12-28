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
/// Draws a <see cref="SchedulePreview"/> as the Progressive Day timeline is drawn: the scale
/// of the day's hours, and under it the day's 48 half-hour blocks.
/// </summary>
internal sealed partial class SchedulePreviewView : Canvas
{
    private const double ScaleHeight = 34;
    private const double BlocksTop = ScaleHeight + 4;
    private const double BlocksHeight = 36;
    private const double LabelSize = 20;

    // Where a label's letters stand under the top of its line, as a browser stands them: see TextLine.
    private const double LabelBaseline = (LabelSize / 2) + (LabelSize * Dashboard.TextLine.BaselineDrop);

    private static readonly FontFamily Narrow = new("Bahnschrift");

    private SchedulePreview? _preview;

    public SchedulePreviewView()
    {
        Height = BlocksTop + BlocksHeight;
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
                new Rectangle { Width = 2, Height = tick.Height, Fill = palette.Scale(tick.InShift ? ScaleColor.Tick : ScaleColor.TickPast) },
                Math.Round(tick.Position * width) - 1,
                ScaleHeight - tick.Height);
        }

        // Every hour's number where there is room for them, or else every second one.
        var step = width / 24 < 36 ? 2 : 1;
        for (var index = 0; index < preview.Labels.Count; index += step)
        {
            var label = preview.Labels[index];
            var block = new TextBlock
            {
                Text = label.Text,
                FontFamily = Narrow,
                FontStretch = Windows.UI.Text.FontStretch.SemiCondensed,
                FontSize = LabelSize,
                FontWeight = FontWeights.Bold,
                CharacterSpacing = 20,
                TextLineBounds = TextLineBounds.Tight,
                Foreground = palette.Scale(label.InShift ? ScaleColor.Label : ScaleColor.LabelPast),
            };
            block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Place(block, Math.Round((label.Position * width) - (block.DesiredSize.Width / 2)), Math.Round(LabelBaseline) - block.DesiredSize.Height);
        }

        var slot = width / preview.Blocks.Count;
        const double Stripe = 4;
        var stripes = palette.Stripes(BlockKind.BreakPassed);
        for (var index = 0; index < preview.Blocks.Count; index++)
        {
            var block = preview.Blocks[index];
            var left = Math.Round((index * slot) + 2);
            var face = new Border
            {
                Width = Math.Max(1, Math.Round(((index + 1) * slot) - 2) - left),
                Height = BlocksHeight,
                CornerRadius = new CornerRadius(4),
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

            Place(face, left, BlocksTop);
        }
    }

    private void Place(FrameworkElement element, double left, double top)
    {
        SetLeft(element, left);
        SetTop(element, top);
        Children.Add(element);
    }
}
