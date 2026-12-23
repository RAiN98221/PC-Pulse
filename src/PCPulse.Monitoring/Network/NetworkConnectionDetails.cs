// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace PCPulse.Monitoring;

/// <summary>
/// A network adapter's connection type and addresses, as Task Manager shows them. The Wi-Fi
/// network name isn't included: reading it needs location access.
/// </summary>
public sealed record NetworkConnectionDetails(NetworkInterfaceType Type, string IPv4, string IPv6)
{
    /// <summary>Gets the connection's name in Windows, such as <c>Ethernet</c> or <c>Wi-Fi 2</c>; empty if unknown.</summary>
    public string ConnectionName { get; init; } = string.Empty;

    /// <summary>Gets the name of the connection type, such as Wi-Fi, or null for types Task Manager doesn't name.</summary>
    public string? TypeName => GetTypeName(Type);

    /// <summary>
    /// Reads the details of the adapter with <paramref name="interfaceId"/>, or else of the adapter
    /// with a default gateway. It takes milliseconds, so callers cache the result.
    /// </summary>
    public static NetworkConnectionDetails? Read(Guid? interfaceId)
    {
        try
        {
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (interfaceId is Guid id
                    ? Guid.TryParse(adapter.Id, out var adapterId) && adapterId == id
                    : IsDefaultConnection(adapter))
                {
                    var addresses = new List<IPAddress>();
                    foreach (var address in adapter.GetIPProperties().UnicastAddresses)
                    {
                        addresses.Add(address.Address);
                    }

                    return new(
                        adapter.NetworkInterfaceType,
                        PickAddress(addresses, AddressFamily.InterNetwork),
                        PickAddress(addresses, AddressFamily.InterNetworkV6))
                    {
                        ConnectionName = adapter.Name,
                    };
                }
            }
        }
        catch (NetworkInformationException)
        {
            // Treat an adapter that can't be read as unknown.
        }

        return null;
    }

    /// <summary>Returns the name of an adapter type, or null for types Task Manager doesn't name.</summary>
    public static string? GetTypeName(NetworkInterfaceType type) => type switch
    {
        NetworkInterfaceType.Wireless80211 => "Wi-Fi",
        NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet or NetworkInterfaceType.FastEthernetT
            or NetworkInterfaceType.FastEthernetFx or NetworkInterfaceType.Ethernet3Megabit => "Ethernet",
        NetworkInterfaceType.Wwanpp or NetworkInterfaceType.Wwanpp2 => "Cellular",
        _ => null,
    };

    /// <summary>
    /// Picks the address to show for a family: a public (global) address first, then a private
    /// one, and a link-local address last, since it only works on the local network segment.
    /// </summary>
    internal static string PickAddress(IEnumerable<IPAddress> addresses, AddressFamily family)
    {
        IPAddress? best = null;
        var bestRank = int.MaxValue;
        foreach (var address in addresses)
        {
            if (address.AddressFamily != family || IPAddress.IsLoopback(address))
            {
                continue;
            }

            var rank = GetRank(address);
            if (rank < bestRank)
            {
                best = address;
                bestRank = rank;
            }
        }

        return best?.ToString() ?? string.Empty;
    }

    private static int GetRank(IPAddress address)
    {
        var bytes = address.GetAddressBytes();
        if (address.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return address.IsIPv6LinkLocal ? 2 : (bytes[0] & 0xE0) == 0x20 ? 0 : 1;
        }

        return bytes[0] == 169 && bytes[1] == 254 ? 2 : 0;
    }

    private static bool IsDefaultConnection(NetworkInterface adapter) =>
        adapter.OperationalStatus == OperationalStatus.Up
        && adapter.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel)
        && adapter.GetIPProperties().GatewayAddresses.Count > 0;
}
