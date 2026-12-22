// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Performance Monitor unit tests
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Windows.Win32.NetworkManagement.Ndis;

namespace PCPulse.Monitoring.Tests;

[TestClass]
public class NetworkTests
{
    private const string AllAdapters = "All network adapters";
    private static readonly Guid EthernetGuid = new("11111111-1111-1111-1111-111111111111");
    private static readonly Guid WifiGuid = new("22222222-2222-2222-2222-222222222222");

    private static readonly IPAddress[] Addresses =
    [
        IPAddress.Parse("fe80::1c2b:3a4d:5e6f:7081"),
        IPAddress.Parse("169.254.10.20"),
        IPAddress.Parse("fd8a:b83e::1"),
        IPAddress.Parse("192.168.1.20"),
        IPAddress.Parse("2001:db8::42"),
        IPAddress.Loopback,
    ];

    [TestMethod]
    public void AggregateComesBeforeIndividualAdapters()
    {
        var stats = CreateNetworkStats();
        stats.ApplySnapshots(
            [
                new(1, EthernetGuid, "Ethernet", 10_000, 2_000, 1_000_000),
                new(2, WifiGuid, "Wi-Fi", 20_000, 4_000, 2_000_000),
            ],
            0);

        stats.ApplySnapshots(
            [
                new(1, EthernetGuid, "Ethernet", 60_000, 27_000, 1_000_000),
                new(2, WifiGuid, "Wi-Fi", 120_000, 29_000, 2_000_000),
            ],
            1);

        Assert.AreEqual(3, stats.Count);
        Assert.AreEqual(AllAdapters, stats.GetNetworkName(0));
        Assert.AreEqual("Ethernet", stats.GetNetworkName(1));
        Assert.AreEqual("Wi-Fi", stats.GetNetworkName(2));

        var aggregate = stats.GetNetworkUsage(0);
        Assert.AreEqual(50_000f, aggregate.Sent);
        Assert.AreEqual(150_000f, aggregate.Received);
        Assert.AreEqual(8f * 200_000 / 3_000_000, aggregate.Usage, 0.0001f);
        Assert.AreEqual(3_000_000d, stats.GetLinkSpeed(0));
    }

    [TestMethod]
    public void CounterResetCountsAsNoTraffic()
    {
        var stats = CreateNetworkStats();
        stats.ApplySnapshots([new(1, EthernetGuid, "Ethernet", 10_000, 5_000, 1_000_000)], 0);

        stats.ApplySnapshots([new(1, EthernetGuid, "Ethernet", 1_000, 5_500, 1_000_000)], 2);

        var ethernet = stats.GetNetworkUsage(1);
        Assert.AreEqual(0f, ethernet.Received);
        Assert.AreEqual(250f, ethernet.Sent);
    }

    [TestMethod]
    public void ReappearingAdapterStartsWithZeroRate()
    {
        var stats = CreateNetworkStats();
        stats.ApplySnapshots([new(1, EthernetGuid, "USB Ethernet", 10_000, 5_000, 1_000_000)], 0);
        stats.ApplySnapshots([], 1);

        stats.ApplySnapshots([new(1, EthernetGuid, "USB Ethernet", 100_000, 50_000, 1_000_000)], 1);

        var ethernet = stats.GetNetworkUsage(1);
        Assert.AreEqual(0f, ethernet.Received);
        Assert.AreEqual(0f, ethernet.Sent);
    }

    [TestMethod]
    public void AdapterIdsTellTheAggregateFromMissingAndLateAdapters()
    {
        var stats = CreateNetworkStats();
        var wifiAdapterId = "network-interface:" + WifiGuid.ToString("D");

        Assert.AreEqual(-1, stats.GetNetworkIndex(wifiAdapterId));

        stats.ApplySnapshots(
            [
                new(1, EthernetGuid, "Ethernet", 10_000, 2_000, 1_000_000),
                new(2, WifiGuid, "Wi-Fi", 20_000, 4_000, 2_000_000),
            ],
            0);

        Assert.AreEqual(NetworkStats.AllPhysicalAdaptersId, stats.GetNetworkId(0));
        Assert.AreEqual(0, stats.GetNetworkIndex(NetworkStats.AllPhysicalAdaptersId));
        Assert.AreEqual(1, stats.GetNetworkIndex(stats.GetNetworkId(1)));
        Assert.AreEqual(2, stats.GetNetworkIndex(wifiAdapterId.ToUpperInvariant()));
        Assert.AreEqual(-1, stats.GetNetworkIndex("network-interface:missing"));
    }

    [TestMethod]
    public void UnknownLinkSpeedStillCountsBytesAndUsageIsCapped()
    {
        var stats = CreateNetworkStats();
        stats.ApplySnapshots(
            [
                new(1, EthernetGuid, "Ethernet", 0, 0, 1_000_000),
                new(2, WifiGuid, "Unknown speed", 0, 0, 0),
            ],
            0);

        stats.ApplySnapshots(
            [
                new(1, EthernetGuid, "Ethernet", 100_000, 0, 1_000_000),
                new(2, WifiGuid, "Unknown speed", 50_000, 0, 0),
            ],
            1);

        var aggregate = stats.GetNetworkUsage(0);
        Assert.AreEqual(150_000f, aggregate.Received);
        Assert.AreEqual(1f, aggregate.Usage);
    }

    [TestMethod]
    public void IndexesWrapAroundAndInvalidOnesMeanTheAggregate()
    {
        var stats = CreateNetworkStats();
        stats.ApplySnapshots([new(1, EthernetGuid, "Ethernet", 0, 0, 0), new(2, WifiGuid, "Wi-Fi", 0, 0, 0)], 0);

        Assert.AreEqual(2, stats.GetPrevNetworkIndex(0));
        Assert.AreEqual(0, stats.GetNextNetworkIndex(2));
        Assert.AreEqual(AllAdapters, stats.GetNetworkName(17));
    }

    [TestMethod]
    public void LinkSpeedIgnoresTheUnknownSpeedSentinel()
    {
        Assert.AreEqual(1_000_000UL, PhysicalNetworkInterfaceSnapshotProvider.GetKnownLinkSpeed(IF_OPER_STATUS.IfOperStatusUp, ulong.MaxValue, 1_000_000));
        Assert.AreEqual(2_000_000UL, PhysicalNetworkInterfaceSnapshotProvider.GetKnownLinkSpeed(IF_OPER_STATUS.IfOperStatusUp, 2_000_000, ulong.MaxValue));
        Assert.AreEqual(0UL, PhysicalNetworkInterfaceSnapshotProvider.GetKnownLinkSpeed(IF_OPER_STATUS.IfOperStatusUp, ulong.MaxValue, ulong.MaxValue));
    }

    [TestMethod]
    public void LinkSpeedIsZeroUnlessTheInterfaceIsUp()
    {
        // A disconnected adapter can still report a speed, such as an unplugged dock's Ethernet.
        foreach (var status in Enum.GetValues<IF_OPER_STATUS>())
        {
            var expected = status == IF_OPER_STATUS.IfOperStatusUp ? 1_000_000_000UL : 0UL;
            Assert.AreEqual(expected, PhysicalNetworkInterfaceSnapshotProvider.GetKnownLinkSpeed(status, 1_000_000_000, 1_000_000_000), status.ToString());
        }
    }

    [TestMethod]
    public void PublicAddressesComeBeforePrivateAndLinkLocalOnes()
    {
        Assert.AreEqual("192.168.1.20", NetworkConnectionDetails.PickAddress(Addresses, AddressFamily.InterNetwork));
        Assert.AreEqual("2001:db8::42", NetworkConnectionDetails.PickAddress(Addresses, AddressFamily.InterNetworkV6));
        Assert.AreEqual("fd8a:b83e::1", NetworkConnectionDetails.PickAddress([Addresses[0], Addresses[2]], AddressFamily.InterNetworkV6));
    }

    [TestMethod]
    public void LinkLocalAddressIsShownWhenItIsTheOnlyOne()
    {
        Assert.AreEqual("169.254.10.20", NetworkConnectionDetails.PickAddress([Addresses[1]], AddressFamily.InterNetwork));
        Assert.AreEqual(string.Empty, NetworkConnectionDetails.PickAddress([IPAddress.Loopback], AddressFamily.InterNetwork));
    }

    [TestMethod]
    public void CommonAdapterTypesHaveNames()
    {
        Assert.AreEqual("Wi-Fi", NetworkConnectionDetails.GetTypeName(NetworkInterfaceType.Wireless80211));
        Assert.AreEqual("Ethernet", NetworkConnectionDetails.GetTypeName(NetworkInterfaceType.GigabitEthernet));
        Assert.AreEqual("Cellular", NetworkConnectionDetails.GetTypeName(NetworkInterfaceType.Wwanpp2));
        Assert.IsNull(NetworkConnectionDetails.GetTypeName(NetworkInterfaceType.Tunnel));
    }

    [TestMethod]
    public void InterfaceIdIsReadFromTheAdapterId()
    {
        var id = Guid.NewGuid();

        Assert.AreEqual(id, NetworkStats.TryGetInterfaceId("network-interface:" + id.ToString("D")));
        Assert.IsNull(NetworkStats.TryGetInterfaceId("network-interface:00000000000ABCDE"));
        Assert.IsNull(NetworkStats.TryGetInterfaceId(NetworkStats.AllPhysicalAdaptersId));
    }

    private static NetworkStats CreateNetworkStats() => new(new UnusedSnapshotProvider(), AllAdapters);

    private sealed class UnusedSnapshotProvider : IPhysicalNetworkInterfaceSnapshotProvider
    {
        public IReadOnlyList<PhysicalNetworkInterfaceSnapshot> GetSnapshots() =>
            throw new InvalidOperationException("This provider is not used by these tests.");
    }
}
