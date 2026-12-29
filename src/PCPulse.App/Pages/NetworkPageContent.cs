using PCPulse.Charts;
using PCPulse.Dashboard;
using PCPulse.Monitoring;

namespace PCPulse.Pages;

/// <summary>One direction of the Network page's graph, in the half of its own.</summary>
/// <param name="Series">The rate in <paramref name="Unit"/>, oldest sample first.</param>
/// <param name="Axis">The scale it is drawn on.</param>
/// <param name="Unit">The unit, such as <c>Kbps</c>.</param>
public sealed record RateTrace(IReadOnlyList<float> Series, ChartAxis Axis, string Unit);

/// <summary>Everything the Network page shows for one sample.</summary>
/// <param name="Title">The connection's name, such as <c>Ethernet</c>, or <c>All network adapters</c>.</param>
/// <param name="Adapter">The adapter's model, where the title is the connection's name.</param>
/// <param name="Type">The kind of connection, such as <c>Wi-Fi</c>; empty if unknown.</param>
/// <param name="Down">Receiving, the upper half of the graph.</param>
/// <param name="Up">Sending, the lower half. Each half has its own unit and scale, as on the Network card.</param>
/// <param name="Utilization">How much of what the connection carries is in use, see <see cref="CardContent.ConnectionLimit"/>.</param>
/// <param name="UtilizationNote">What that is measured against, such as <c>Of 100 Mbps</c>.</param>
/// <param name="IsDefault">Whether this is what the dashboard's Network card shows.</param>
public sealed record NetworkPageContent(
    string Title,
    string Adapter,
    string Type,
    string Receive,
    string Send,
    RateTrace Down,
    RateTrace Up,
    string Stats,
    string LinkSpeed,
    string Utilization,
    string UtilizationNote,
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
    /// <param name="details">The connection's type and addresses, once they have been read.</param>
    /// <param name="networkCount">How many entries there are to step through, all adapters together included.</param>
    /// <param name="newestSamples">How many of the samples belong to the newest second, see <see cref="StepSeconds.NewestSamples"/>.</param>
    public static NetworkPageContent From(
        string name,
        float received,
        float sent,
        IReadOnlyList<float> receivedHistory,
        IReadOnlyList<float> sentHistory,
        double linkSpeed,
        NetworkConnectionDetails? details,
        bool isAllAdapters,
        int networkCount,
        bool isDefault,
        SpeedUnit unit = SpeedUnit.BitsPerSecond,
        int newestSamples = SampleHistory.PerSecond)
    {
        // An adapter is known by its connection's name, with its model beside it.
        var connection = isAllAdapters ? string.Empty : details?.ConnectionName ?? string.Empty;
        var title = connection.Length > 0 ? connection : name;
        var receiveText = MetricFormat.FormatRate(received, unit);
        var sendText = MetricFormat.FormatRate(sent, unit);
        var down = CardContent.CloseRate(receivedHistory, unit, newestSamples);
        var up = CardContent.CloseRate(sentHistory, unit, newestSamples);
        return new(
            title,
            connection.Length > 0 && !string.Equals(connection, name, StringComparison.OrdinalIgnoreCase) ? name : string.Empty,
            isAllAdapters ? string.Empty : details?.TypeName ?? string.Empty,
            receiveText,
            sendText,
            new(down.InUnit, down.Axis, down.Unit),
            new(up.InUnit, up.Axis, up.Unit),
            $"Peak ↓ {MetricFormat.FormatRate(down.Peak, unit)} · ↑ {MetricFormat.FormatRate(up.Peak, unit)}",
            PageText.LinkSpeed(linkSpeed),
            CardText.Percent(CardContent.ConnectionUse(received, sent, linkSpeed)),
            "Of " + PageText.LinkSpeed(CardContent.ConnectionLimit(linkSpeed)),
            Or(details?.IPv4),
            Or(details?.IPv6),
            networkCount > 1,
            isDefault,
            $"{title}, receiving {receiveText}, sending {sendText}");
    }

    private static string Or(string? text) => string.IsNullOrEmpty(text) ? CardContent.NoReading : text;
}
