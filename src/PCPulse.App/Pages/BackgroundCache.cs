namespace PCPulse.Pages;

/// <summary>
/// Facts that take too long to read while drawing, such as a disk's volumes. They are read on a
/// background thread and kept; one older than <paramref name="maxAge"/> is read again, and stays
/// in use until the new reading is in.
/// </summary>
/// <param name="read">Reads the fact for a key. Runs on a thread-pool thread.</param>
/// <param name="maxAge">How long a reading is good for.</param>
/// <param name="arrived">Called, on a thread-pool thread, when a key gets its first reading.</param>
public sealed class BackgroundCache<TKey, TValue>(Func<TKey, TValue> read, TimeSpan maxAge, Action arrived)
    where TKey : notnull
{
    private readonly Dictionary<TKey, (TValue Value, long ReadAt)> _readings = [];
    private readonly HashSet<TKey> _reading = [];

    /// <summary>
    /// Gets the last reading for <paramref name="key"/>, starting a new one if there is none or
    /// it is old. Returns false until the first reading is in.
    /// </summary>
    public bool TryGet(TKey key, out TValue value)
    {
        bool found, start;
        lock (_readings)
        {
            found = _readings.TryGetValue(key, out var reading);
            value = reading.Value;
            var stale = !found || Environment.TickCount64 - reading.ReadAt >= maxAge.TotalMilliseconds;
            start = stale && _reading.Add(key);
        }

        if (start)
        {
            _ = Task.Run(() => Read(key));
        }

        return found;
    }

    private void Read(TKey key)
    {
        var first = false;
        try
        {
            var value = read(key);
            lock (_readings)
            {
                first = !_readings.ContainsKey(key);
                _readings[key] = (value, Environment.TickCount64);
            }
        }
        finally
        {
            lock (_readings)
            {
                _reading.Remove(key);
            }
        }

        if (first)
        {
            arrived();
        }
    }
}
