using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>Everything the Network page shows for one sample.</summary>
/// <param name="Title">The connection's name, such as <c>Ethernet</c>, or <c>All network adapters</c>.</param>
/// <param name="Adapter">The adapter's model, where the title is the connection's name.</param>
/// <param name="Type">The kind of connection, such as <c>Wi-Fi</c>; empty if unknown.</param>
/// <param name="IsDefault">Whether this is what the dashboard's Network card shows.</param>
public sealed record NetworkPageContent(
    string Title,
    string Adapter,
    string Type,
    string Receive,
    string Send,
    RateChart Chart,
    string Stats,
    string LinkSpeed,
    string Utilization,
    string IPv4,
    string IPv6,
    bool HasOtherNetworks,
    bool IsDefault,
    string Description)
{
    /// <param name="name">The adapter's name as <see cref="NetworkStats"/> gives it.</param>
    /// <param name="received">The receive rate in bytes per second.</param>
    /// <param name="sent">The send rate in bytes per second.</param>
    /// <param name="linkSpeed">The link speed in bits per second.</param>
    /// <param name="usedPercent">The share of the link speed in use, 0 to 100.</param>
    /// <param name="details">The connection's type and addresses, once they have been read.</param>
    /// <param name="networkCount">How many entries there are to step through, all adapters together included.</param>
    public static NetworkPageContent From(
        string name,
        float received,
        float sent,
        IReadOnlyList<float> receivedHistory,
        IReadOnlyList<float> sentHistory,
        double linkSpeed,
        double usedPercent,
        NetworkConnectionDetails? details,
        bool isAllAdapters,
        int networkCount,
        bool isDefault,
        SpeedUnit unit = SpeedUnit.BitsPerSecond)
    {
        // An adapter is known by its connection's name, with its model beside it.
        var connection = isAllAdapters ? string.Empty : details?.ConnectionName ?? string.Empty;
        var title = connection.Length > 0 ? connection : name;
        var receiveText = MetricFormat.FormatRate(received, unit);
        var sendText = MetricFormat.FormatRate(sent, unit);
        var chart = RateChart.From(receivedHistory, sentHistory, unit);
        return new(
            title,
            connection.Length > 0 && !string.Equals(connection, name, StringComparison.OrdinalIgnoreCase) ? name : string.Empty,
            isAllAdapters ? string.Empty : details?.TypeName ?? string.Empty,
            receiveText,
            sendText,
            chart,
            $"Peak ↓ {chart.FirstPeak} · ↑ {chart.SecondPeak}",
            PageText.LinkSpeed(linkSpeed),
            CardText.Percent(usedPercent),
            Or(details?.IPv4),
            Or(details?.IPv6),
            networkCount > 1,
            isDefault,
            $"{title}, receiving {receiveText}, sending {sendText}");
    }

    private static string Or(string? text) => string.IsNullOrEmpty(text) ? CardContent.NoReading : text;
}
