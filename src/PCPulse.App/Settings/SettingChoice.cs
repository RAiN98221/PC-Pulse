using System.Globalization;
using PCPulse.Kiosk;

namespace PCPulse.Settings;

/// <summary>One line of a list in the settings window: what is saved, and what is shown for it.</summary>
public sealed record SettingChoice(string Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>The displays the dashboard can be put on.</summary>
public static class DisplayChoices
{
    /// <summary>
    /// Lists the attached displays by hardware id, with the one the dashboard is set to. That one is
    /// listed even while it is unplugged, as the dashboard is waiting for it.
    /// </summary>
    /// <param name="names">The monitors' own names by hardware id, where Windows knows them.</param>
    /// <param name="wantedId">The display in use: a hardware id, or <c>primary</c>.</param>
    public static (IReadOnlyList<SettingChoice> Choices, int Selected) From(
        IReadOnlyList<DisplayInfo> displays, IReadOnlyDictionary<string, string> names, string wantedId)
    {
        var choices = new List<SettingChoice>();
        foreach (var display in displays)
        {
            // Two monitors of one model share an id, so they are one choice: the one the dashboard would go to.
            if (display.HardwareId.Length > 0
                && !choices.Exists(choice => choice.Value.Equals(display.HardwareId, StringComparison.OrdinalIgnoreCase))
                && DisplayInfo.Find(displays, display.HardwareId) is { } shown)
            {
                choices.Add(new(shown.HardwareId, Label(shown, names.GetValueOrDefault(shown.HardwareId))));
            }
        }

        var wanted = DisplayInfo.Find(displays, wantedId)?.HardwareId ?? string.Empty;
        var selected = choices.FindIndex(choice => choice.Value.Equals(wanted, StringComparison.OrdinalIgnoreCase));
        if (selected < 0 && wantedId.Length > 0)
        {
            choices.Add(new(wantedId, wantedId + " · not connected"));
            selected = choices.Count - 1;
        }

        return (choices, selected);
    }

    /// <summary>A display in words, such as <c>HJ070NA (HJP7000) · 1920 × 1080</c>.</summary>
    public static string Label(DisplayInfo display, string? name)
    {
        var model = string.IsNullOrWhiteSpace(name) || name.Equals(display.HardwareId, StringComparison.OrdinalIgnoreCase)
            ? display.HardwareId
            : $"{name} ({display.HardwareId})";
        var text = string.Create(CultureInfo.InvariantCulture, $"{model} · {display.Width} × {display.Height}");
        return display.IsPrimary ? text + " · main display" : text;
    }
}
