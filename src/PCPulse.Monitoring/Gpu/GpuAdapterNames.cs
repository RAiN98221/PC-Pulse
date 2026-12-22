// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using Windows.Win32;
using Windows.Win32.Graphics.Dxgi;

namespace PCPulse.Monitoring;

/// <summary>
/// Resolves friendly GPU adapter names (and whether an adapter is a software renderer) keyed by
/// adapter LUID, using DXGI. The "GPU Engine" performance counters identify each adapter by its
/// LUID but not by name, so the DXGI adapters are enumerated and matched up.
/// </summary>
internal static class GpuAdapterNames
{
    internal readonly record struct AdapterInfo(string Description, bool IsSoftware, ulong DedicatedVideoMemory = 0, ulong SharedSystemMemory = 0);

    /// <summary>
    /// Shortens a driver's description for a label, such as <c>NVIDIA GeForce RTX 4070</c> to
    /// <c>RTX 4070</c>. Drivers have no separate short model field; unrecognized names are kept.
    /// </summary>
    internal static string GetShortName(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return string.Empty;
        }

        var name = description
            .Replace("(R)", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("(TM)", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("\u00ae", string.Empty, StringComparison.Ordinal)
            .Replace("\u2122", string.Empty, StringComparison.Ordinal);
        name = string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        // Some drivers append details in parentheses, such as the core count and architecture,
        // that make the name too long for a label.
        if (name.EndsWith(')') && name.LastIndexOf(" (", StringComparison.Ordinal) is > 0 and var detailsStart)
        {
            name = name[..detailsStart];
        }

        var original = name;

        if (name.StartsWith("NVIDIA ", StringComparison.OrdinalIgnoreCase))
        {
            name = RemovePrefix(name, "NVIDIA ");
            name = RemovePrefix(name, "GeForce ").Replace(" GeForce ", " ", StringComparison.OrdinalIgnoreCase);
            if (name.StartsWith("Quadro RTX ", StringComparison.OrdinalIgnoreCase))
            {
                name = RemovePrefix(name, "Quadro ");
            }

            name = RemoveSuffix(name, " Laptop GPU");
            name = RemoveSuffix(name, " GPU");
            name = RemoveSuffix(name, " Generation");
        }
        else if (name.StartsWith("AMD ", StringComparison.OrdinalIgnoreCase) || name.StartsWith("ATI ", StringComparison.OrdinalIgnoreCase))
        {
            name = name[4..];
            if (name.StartsWith("Radeon RX ", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Radeon Pro ", StringComparison.OrdinalIgnoreCase))
            {
                name = RemovePrefix(name, "Radeon ");
            }

            if (!name.Equals("Radeon Graphics", StringComparison.OrdinalIgnoreCase))
            {
                name = RemoveSuffix(name, " Graphics");
            }
        }
        else if (name.StartsWith("Intel ", StringComparison.OrdinalIgnoreCase))
        {
            name = RemovePrefix(name, "Intel ");
            if (name.StartsWith("UHD Graphics ", StringComparison.OrdinalIgnoreCase))
            {
                name = "UHD " + name[13..];
            }
            else if (name.StartsWith("HD Graphics ", StringComparison.OrdinalIgnoreCase))
            {
                name = "HD " + name[12..];
            }
            else if (name.StartsWith("Iris ", StringComparison.OrdinalIgnoreCase) || name.StartsWith("Arc ", StringComparison.OrdinalIgnoreCase))
            {
                name = RemoveSuffix(name, " Graphics");
            }
        }

        return string.IsNullOrWhiteSpace(name) || name.Equals("Graphics", StringComparison.OrdinalIgnoreCase) ? original : name;
    }

    private static string RemovePrefix(string name, string prefix) =>
        name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? name[prefix.Length..] : name;

    private static string RemoveSuffix(string name, string suffix) =>
        name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? name[..^suffix.Length] : name;

    /// <summary>
    /// Enumerates the system's DXGI adapters and returns their descriptions keyed by LUID, as
    /// <c>(HighPart &lt;&lt; 32) | LowPart</c>, matching <see cref="GpuStats"/>. Returns an
    /// empty map on any failure; callers fall back to generic names.
    /// </summary>
    internal static unsafe Dictionary<long, AdapterInfo> GetByLuid()
    {
        var adapters = new Dictionary<long, AdapterInfo>();

        IDXGIFactory1* factory = null;

        try
        {
            var iid = IDXGIFactory1.IID_Guid;
            void* factoryPtr = null;
            if (PInvoke.CreateDXGIFactory1(&iid, &factoryPtr).Failed || factoryPtr is null)
            {
                return adapters;
            }

            factory = (IDXGIFactory1*)factoryPtr;

            for (uint index = 0; ; index++)
            {
                IDXGIAdapter1* adapter = null;

                // EnumAdapters1 returns DXGI_ERROR_NOT_FOUND past the last adapter.
                if (factory->EnumAdapters1(index, &adapter).Failed || adapter is null)
                {
                    break;
                }

                try
                {
                    DXGI_ADAPTER_DESC1 desc = default;
                    if (adapter->GetDesc1(&desc).Failed)
                    {
                        continue;
                    }

                    var luidKey = ((long)(uint)desc.AdapterLuid.HighPart << 32) | desc.AdapterLuid.LowPart;
                    var isSoftware = (desc.Flags & DXGI_ADAPTER_FLAG.DXGI_ADAPTER_FLAG_SOFTWARE) != 0;

                    // ToString() stops at the null terminator.
                    var description = desc.Description.ToString();

                    adapters[luidKey] = new AdapterInfo(description, isSoftware, desc.DedicatedVideoMemory, desc.SharedSystemMemory);
                }
                finally
                {
                    adapter->Release();
                }
            }
        }
        catch (Exception ex)
        {
            MonitorLog.Error("Failed to enumerate DXGI adapters for GPU names.", ex);
        }
        finally
        {
            if (factory is not null)
            {
                factory->Release();
            }
        }

        return adapters;
    }
}
