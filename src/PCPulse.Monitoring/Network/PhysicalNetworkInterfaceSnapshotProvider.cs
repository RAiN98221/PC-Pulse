// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.ComponentModel;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.NetworkManagement.Ndis;

namespace PCPulse.Monitoring;

internal readonly record struct PhysicalNetworkInterfaceSnapshot(
    ulong InterfaceLuid,
    Guid InterfaceGuid,
    string Name,
    ulong ReceivedBytes,
    ulong SentBytes,
    ulong LinkSpeed);

internal interface IPhysicalNetworkInterfaceSnapshotProvider
{
    IReadOnlyList<PhysicalNetworkInterfaceSnapshot> GetSnapshots();
}

/// <summary>Reads the byte counters of the hardware network interfaces with GetIfTable2.</summary>
internal sealed class PhysicalNetworkInterfaceSnapshotProvider : IPhysicalNetworkInterfaceSnapshotProvider
{
    public unsafe IReadOnlyList<PhysicalNetworkInterfaceSnapshot> GetSnapshots()
    {
        var result = PInvoke.GetIfTable2(out var table);
        if (result != WIN32_ERROR.NO_ERROR)
        {
            throw new Win32Exception(unchecked((int)result));
        }

        if (table is null)
        {
            return [];
        }

        try
        {
            var snapshots = new List<PhysicalNetworkInterfaceSnapshot>(checked((int)table->NumEntries));
            foreach (ref readonly var row in table->Table.AsSpan(checked((int)table->NumEntries)))
            {
                // Skip virtual adapters, filter drivers such as VPN and Hyper-V filters, and endpoints.
                var flags = row.InterfaceAndOperStatusFlags;
                if (!flags.HardwareInterface || flags.FilterInterface || flags.EndPointInterface)
                {
                    continue;
                }

                var name = row.Description.ToString();
                if (string.IsNullOrWhiteSpace(name))
                {
                    name = row.Alias.ToString();
                }

                if (string.IsNullOrWhiteSpace(name))
                {
                    name = row.InterfaceGuid.ToString();
                }

                snapshots.Add(new(
                    row.InterfaceLuid.Value,
                    row.InterfaceGuid,
                    name,
                    row.InOctets,
                    row.OutOctets,
                    GetKnownLinkSpeed(row.OperStatus, row.ReceiveLinkSpeed, row.TransmitLinkSpeed)));
            }

            snapshots.Sort(static (left, right) =>
            {
                var nameComparison = StringComparer.OrdinalIgnoreCase.Compare(left.Name, right.Name);
                return nameComparison != 0 ? nameComparison : left.InterfaceLuid.CompareTo(right.InterfaceLuid);
            });

            return snapshots;
        }
        finally
        {
            PInvoke.FreeMibTable(table);
        }
    }

    /// <summary>
    /// Returns the link speed in bits per second, or 0 when it's unknown or the interface isn't up. An adapter
    /// that's disconnected or no longer present can still report a speed, such as an unplugged dock's Ethernet.
    /// </summary>
    internal static ulong GetKnownLinkSpeed(IF_OPER_STATUS operStatus, ulong receiveLinkSpeed, ulong transmitLinkSpeed)
    {
        if (operStatus != IF_OPER_STATUS.IfOperStatusUp)
        {
            return 0;
        }

        var knownReceiveLinkSpeed = receiveLinkSpeed == ulong.MaxValue ? 0 : receiveLinkSpeed;
        var knownTransmitLinkSpeed = transmitLinkSpeed == ulong.MaxValue ? 0 : transmitLinkSpeed;
        return Math.Max(knownReceiveLinkSpeed, knownTransmitLinkSpeed);
    }
}
