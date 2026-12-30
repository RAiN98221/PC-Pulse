using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using PCPulse.Dashboard;

namespace PCPulse.Settings;

/// <summary>The temperature range of one kind of device, in the Temperatures section of the settings.</summary>
public sealed partial class TemperatureRangeRow : UserControl
{
    private readonly SolidColorBrush _brush = new();
    private TemperatureRangeView? _view;

    // Set while the lists are being filled in, which is not the user choosing.
    private bool _showing;

    public TemperatureRangeRow()
    {
        InitializeComponent();
        Bar.Fill = _brush;
        Value.Ink = _brush;
    }

    /// <summary>
    /// Raised when the user picks from one of the lists: 0 for the start, 1 for the warning
    /// level, 2 for the critical level, with the place of the choice.
    /// </summary>
    public event Action<TemperatureRangeView, int, int>? Chosen;

    /// <summary>Gets the kind of device the row is for.</summary>
    public TemperatureDevice? Device => _view?.Device;

    public void Show(TemperatureRangeView view)
    {
        _view = view;
        Icon.Glyph = view.Device switch
        {
            TemperatureDevice.Cpu => "\uE950",
            TemperatureDevice.Gpu => "\uE7F4",
            _ => "\uEDA2",
        };
        NameText.Text = view.Name;
        HintText.Text = view.Hint;
        AutomationProperties.SetName(this, view.Name);

        var reading = view.Reading;
        BarFrom.Text = reading.BarStart.ToString(CultureInfo.InvariantCulture);
        BarTo.Text = reading.BarLimit.ToString(CultureInfo.InvariantCulture);
        Bar.Show(reading.IsAvailable ? reading.Bar : null, reading.WarningMark);

        // A device that can't be read keeps its three places, unlit.
        Value.IsUnlit = !reading.IsAvailable;
        Value.Text = reading.IsAvailable ? reading.Text : " °C";
        if (reading.Color is { } color)
        {
            _brush.Color = color.ToColor();
        }

        AutomationProperties.SetName(Now, reading.IsAvailable
            ? $"{reading.Description}, on a bar from {reading.BarStart} to {reading.BarLimit} degrees"
            : reading.Description);

        Fill(StartBox, StartTint, StartRing, view.Start, view.Name + " start");
        Fill(WarningBox, WarningTint, WarningRing, view.Warning, view.Name + " warning level");
        Fill(CriticalBox, CriticalTint, CriticalRing, view.Critical, view.Name + " critical level");
    }

    // Puts the choices in a list, leaving it alone while it is open or already shows them.
    private void Fill(ComboBox list, Border tint, Border ring, TemperatureChoices choices, string name)
    {
        if (list.IsDropDownOpen)
        {
            return;
        }

        _showing = true;
        if (list.ItemsSource is not IReadOnlyList<string> shown || !shown.SequenceEqual(choices.Labels))
        {
            list.ItemsSource = choices.Labels;
        }

        if (list.SelectedIndex != choices.Selected)
        {
            list.SelectedIndex = choices.Selected;
        }

        _showing = false;
        tint.Visibility = ring.Visibility = choices.IsOwn ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(list, name);
        AutomationProperties.SetHelpText(list, choices.IsOwn ? "Set by hand" : string.Empty);
    }

    private void OnChosen(object sender, SelectionChangedEventArgs e)
    {
        if (_showing || _view is not { } view || sender is not ComboBox { SelectedIndex: >= 0 } list)
        {
            return;
        }

        Chosen?.Invoke(view, ReferenceEquals(list, StartBox) ? 0 : ReferenceEquals(list, WarningBox) ? 1 : 2, list.SelectedIndex);
    }
}
