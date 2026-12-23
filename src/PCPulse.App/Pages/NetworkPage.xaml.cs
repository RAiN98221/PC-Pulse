using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace PCPulse.Pages;

/// <summary>
/// The detail page for one network adapter, or for all of them together, with buttons to step
/// through them and to make the one showing the Network card's.
/// </summary>
public sealed partial class NetworkPage : UserControl, IDetailPage
{
    private const string EthernetGlyph = "\uE839";
    private const string WiFiGlyph = "\uE701";
    private const string StarGlyph = "\uE734";
    private const string FilledStarGlyph = "\uE735";

    public NetworkPage()
    {
        InitializeComponent();
        Page.BackRequested += (_, _) => BackRequested?.Invoke(this, EventArgs.Empty);
        Previous.Click += (_, _) => PreviousRequested?.Invoke(this, EventArgs.Empty);
        Next.Click += (_, _) => NextRequested?.Invoke(this, EventArgs.Empty);
        Default.Click += (_, _) => SetDefaultRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? BackRequested;

    /// <summary>Raised when the network before this one is asked for.</summary>
    public event EventHandler? PreviousRequested;

    /// <summary>Raised when the network after this one is asked for.</summary>
    public event EventHandler? NextRequested;

    /// <summary>Raised when the network showing is to become the one on the Network card.</summary>
    public event EventHandler? SetDefaultRequested;

    public void FocusBack() => Page.FocusBack();

    /// <summary>Shows a new sample.</summary>
    public void Show(NetworkPageContent content)
    {
        var glyph = content.Type == "Wi-Fi" ? WiFiGlyph : EthernetGlyph;
        Page.Title = content.Title;
        Page.Glyph = glyph;
        Previous.Visibility = Next.Visibility = Default.Visibility = content.HasOtherNetworks ? Visibility.Visible : Visibility.Collapsed;

        // The network on the card says so, and can't be made the default twice.
        if (Default.IsAvailable == content.IsDefault)
        {
            // Pressing the button disables it, which would leave the keyboard nowhere.
            if (content.IsDefault && FocusManager.GetFocusedElement(XamlRoot) is DependencyObject focused && IsInside(focused, Default))
            {
                Page.FocusBack();
            }

            Default.IsAvailable = !content.IsDefault;
            Default.Glyph = content.IsDefault ? FilledStarGlyph : StarGlyph;
            Default.Text = content.IsDefault ? "Default" : "Set as default";
        }

        Receive.Value = content.Receive;
        Send.Value = content.Send;
        ChartTitle.Text = $"Throughput ({content.Chart.Unit})";
        ChartMax.Text = content.Chart.MaxLabel;
        Chart.Show(content.Chart.Series, content.Chart.Axis);
        Legend.Show(new[] { "Receive", "Send" }, new Brush?[] { Chart.Stroke, Chart.SecondStroke });

        Adapter.Text = content.Adapter;
        ConnectionType.Glyph = glyph;
        ConnectionType.Text = content.Type;
        AdapterLine.Visibility = content.Adapter.Length > 0 || content.Type.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        LinkSpeed.Value = content.LinkSpeed;
        Utilization.Value = content.Utilization;
        IPv4.Value = content.IPv4;
        IPv6.Value = content.IPv6;
        AutomationProperties.SetName(this, content.Description);
    }

    private static bool IsInside(DependencyObject element, DependencyObject ancestor)
    {
        for (var current = element; current is not null; current = VisualTreeHelper.GetParent(current))
        {
            if (ReferenceEquals(current, ancestor))
            {
                return true;
            }
        }

        return false;
    }
}
