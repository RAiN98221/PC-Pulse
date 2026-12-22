// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Globalization;

namespace PCPulse.Monitoring;

/// <summary>How full a volume is: normal, then warning and attention as it fills up.</summary>
public enum CapacityLevel
{
    Normal,
    Warning,
    Attention,
}

/// <summary>A ready volume's name and capacity.</summary>
public readonly record struct VolumeInfo(string Name, ulong FreeBytes, ulong TotalBytes, double UsedPercent)
{
    public CapacityLevel Level => DiskVolumes.GetCapacityLevel(UsedPercent);
}

/// <summary>
/// Describes the volumes of a physical disk. Disk counter instance names look like
/// <c>0 C: Z:</c>: the disk number followed by its drive letters.
/// </summary>
public static class DiskVolumes
{
    private const double WarningPercent = 85;
    private const double AttentionPercent = 95;

    /// <summary>Returns the drive letters (such as <c>C:</c>) in a disk instance name.</summary>
    public static IReadOnlyList<string> GetDriveLetters(string instanceName)
    {
        var letters = new List<string>();
        foreach (var token in instanceName.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length == 2 && char.IsAsciiLetter(token[0]) && token[1] == ':')
            {
                letters.Add(token.ToUpperInvariant());
            }
        }

        return letters;
    }

    /// <summary>Formats <c>0 C: Z:</c> as <c>Disk 0 (C: Z:)</c>, as Task Manager does.</summary>
    public static string GetDisplayName(string instanceName)
    {
        if (!TryGetDiskNumber(instanceName, out var number))
        {
            return instanceName;
        }

        var letters = GetDriveLetters(instanceName);
        return letters.Count == 0
            ? string.Format(CultureInfo.CurrentCulture, "Disk {0}", number)
            : string.Format(CultureInfo.CurrentCulture, "Disk {0} ({1})", number, string.Join(' ', letters));
    }

    /// <summary>Reads the disk number, such as 0, from an instance name such as <c>0 C: Z:</c>.</summary>
    public static bool TryGetDiskNumber(string instanceName, out int number)
    {
        number = 0;
        var parts = instanceName.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 && int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out number);
    }

    /// <summary>Describes a disk as Task Manager does, such as <c>SSD (NVMe)</c>, or returns null if unknown.</summary>
    public static string? GetTypeText(DiskDeviceInfo info)
    {
        var type = info.IsSolidState switch
        {
            true => "SSD",
            false => "HDD",
            null => null,
        };
        return (type, info.BusName) switch
        {
            (not null, not null) => $"{type} ({info.BusName})",
            (not null, null) => type,
            (null, not null) => info.BusName,
            _ => null,
        };
    }

    public static CapacityLevel GetCapacityLevel(double usedPercent) => usedPercent switch
    {
        >= AttentionPercent => CapacityLevel.Attention,
        >= WarningPercent => CapacityLevel.Warning,
        _ => CapacityLevel.Normal,
    };

    /// <summary>Reads the capacity of each ready volume on a disk. It touches the file system, so call it off the UI thread.</summary>
    public static IReadOnlyList<VolumeInfo> GetVolumes(string instanceName)
    {
        var volumes = new List<VolumeInfo>();
        foreach (var letter in GetDriveLetters(instanceName))
        {
            try
            {
                var drive = new DriveInfo(letter);
                if (!drive.IsReady || drive.TotalSize <= 0)
                {
                    continue;
                }

                var usedPercent = (drive.TotalSize - drive.TotalFreeSpace) * 100.0 / drive.TotalSize;
                var name = string.IsNullOrWhiteSpace(drive.VolumeLabel) ? letter : $"{drive.VolumeLabel} ({letter})";
                volumes.Add(new VolumeInfo(name, (ulong)drive.TotalFreeSpace, (ulong)drive.TotalSize, Math.Round(usedPercent, 1)));
            }
            catch (Exception)
            {
                // Skip volumes that disappear or deny access while they're being read.
            }
        }

        return volumes;
    }
}
