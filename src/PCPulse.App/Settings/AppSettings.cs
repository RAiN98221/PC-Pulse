using System.Text.Json;
using System.Text.Json.Serialization;
using PCPulse.Kiosk;

namespace PCPulse.Settings;

/// <summary>What PC Pulse remembers between runs; the settings pages change it.</summary>
public sealed record AppSettings
{
    /// <summary>
    /// Gets the id of the network adapter the dashboard's Network card shows, as
    /// <c>NetworkStats.GetNetworkId</c> gives it. Null, or an adapter that is gone, means all adapters together.
    /// </summary>
    public string? NetworkAdapterId { get; init; }

    /// <summary>Gets the colours the dashboard uses: Windows' own, light or dark.</summary>
    public AppTheme Theme { get; init; } = AppTheme.System;

    /// <summary>
    /// Gets the display the dashboard fills: a monitor hardware id such as <c>HJP7000</c>, or
    /// <c>primary</c>. Null means the 7-inch panel PC Pulse was made for.
    /// </summary>
    public string? DisplayId { get; init; }

    /// <summary>
    /// Gets the corner of the display the dashboard was last made full screen on. It tells two
    /// monitors of one model apart, which share a <see cref="DisplayId"/>. Null until then.
    /// </summary>
    public ScreenPoint? DisplayAt { get; init; }

    /// <summary>
    /// Gets whether the dashboard fills its display. Off, it is an ordinary window that can be
    /// moved to any display and sized.
    /// </summary>
    public bool FullScreen { get; init; } = true;

    /// <summary>Gets where the dashboard's ordinary window was left. Null until it has been shown.</summary>
    public WindowBounds? Window { get; init; }

    /// <summary>
    /// Gets the number of the disk the dashboard's Disk card shows, as Windows numbers them.
    /// Null, or a disk that is gone, means the disk Windows is on.
    /// </summary>
    public int? DiskNumber { get; init; }

    /// <summary>
    /// Gets whether the sensors only an administrator can read are shown: the CPU and hard
    /// drives. While on, Windows asks for administrator rights each time PC Pulse starts.
    /// </summary>
    public bool AllTemperatureSensors { get; init; }

    /// <summary>
    /// Gets the temperature ranges set by hand for each kind of device: where its bar starts and
    /// from where it is shown as warm and as at its limit. What isn't set is the device's own.
    /// </summary>
    public TemperatureSettings Temperatures { get; init; } = new();

    /// <summary>Gets what the Progressive Day clock remembers.</summary>
    public ClockSettings Clock { get; init; } = new();

    /// <summary>Returns these settings with anything a hand-edited file left out filled in.</summary>
    public AppSettings Normalized() => this with
    {
        Clock = (Clock ?? new()).Normalized(),
        Temperatures = (Temperatures ?? new()).Normalized(),
        Theme = Enum.IsDefined(Theme) ? Theme : AppTheme.System,
        DisplayId = string.IsNullOrWhiteSpace(DisplayId) ? null : DisplayId.Trim(),
        Window = Window is { IsUsable: true } ? Window : null,
    };
}

[JsonSourceGenerationOptions(
    WriteIndented = true,
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    PropertyNameCaseInsensitive = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    UseStringEnumConverter = true,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class AppSettingsJson : JsonSerializerContext;

/// <summary>Keeps <see cref="AppSettings"/> in a JSON file. A missing or damaged file means the defaults.</summary>
public sealed class SettingsStore(string path)
{
    /// <summary>The settings file of the signed-in user: <c>%LOCALAPPDATA%\PCPulse\settings.json</c>.</summary>
    public static string DefaultPath =>
        System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCPulse", "settings.json");

    public string Path { get; } = path;

    /// <summary>
    /// Gets where the settings file was kept when <see cref="Load"/> couldn't make sense of it, as
    /// after a slip in an edit by hand. The defaults are used then, and the next save would
    /// otherwise be the end of what the file held. Null when the file was read or there was none.
    /// </summary>
    public string? UnreadableCopy { get; private set; }

    /// <summary>
    /// The store for a run started with <paramref name="args"/>: the file after <c>--settings</c>,
    /// which tests use to leave the real settings alone, or else <see cref="DefaultPath"/>.
    /// </summary>
    public static SettingsStore FromArguments(IReadOnlyList<string> args)
    {
        for (var i = 0; i < args.Count - 1; i++)
        {
            if (string.Equals(args[i], "--settings", StringComparison.OrdinalIgnoreCase) && args[i + 1].Length > 0)
            {
                return new(args[i + 1]);
            }
        }

        return new(DefaultPath);
    }

    public AppSettings Load()
    {
        try
        {
            return File.Exists(Path)
                ? (JsonSerializer.Deserialize(File.ReadAllText(Path), AppSettingsJson.Default.AppSettings) ?? new AppSettings()).Normalized()
                : new AppSettings();
        }
        catch (JsonException)
        {
            UnreadableCopy = KeepUnreadable();
            return new AppSettings();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
        }
    }

    private string? KeepUnreadable()
    {
        try
        {
            var copy = Path + ".unreadable";
            File.Copy(Path, copy, overwrite: true);
            return copy;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Saves the settings; returns false if the file couldn't be written.</summary>
    public bool Save(AppSettings settings)
    {
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(Path))!);

            // Written beside the file and moved over it, so a crash can't leave half a file.
            var temporary = Path + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, AppSettingsJson.Default.AppSettings));
            File.Move(temporary, Path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
