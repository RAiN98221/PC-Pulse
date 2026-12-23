using System.Text.Json;
using System.Text.Json.Serialization;

namespace PCPulse.Settings;

/// <summary>What PC Pulse remembers between runs. The settings window (a later step) will add to it.</summary>
public sealed record AppSettings
{
    /// <summary>
    /// Gets the id of the network adapter the dashboard's Network card shows, as
    /// <c>NetworkStats.GetNetworkId</c> gives it. Null, or an adapter that is gone, means all adapters together.
    /// </summary>
    public string? NetworkAdapterId { get; init; }

    /// <summary>Gets what the Progressive Day clock remembers.</summary>
    public ClockSettings Clock { get; init; } = new();

    /// <summary>Returns these settings with anything a hand-edited file left out filled in.</summary>
    public AppSettings Normalized() => this with { Clock = (Clock ?? new()).Normalized() };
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
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new AppSettings();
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
