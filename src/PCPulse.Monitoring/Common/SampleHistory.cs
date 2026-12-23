// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

namespace PCPulse.Monitoring;

/// <summary>A fixed-length, thread-safe history of the last minute's samples, oldest first.</summary>
public sealed class SampleHistory
{
    /// <summary>How many samples the monitor takes each second. Two is Task Manager's "High" speed.</summary>
    public const int PerSecond = 2;

    /// <summary>The number of samples each history keeps: one minute.</summary>
    public const int Length = 60 * PerSecond;

    /// <summary>The time between two samples.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(1.0 / PerSecond);

    private readonly Lock _lock = new();
    private readonly Queue<float> _values = new(Length);

    public void Add(float value)
    {
        lock (_lock)
        {
            while (_values.Count >= Length)
            {
                _values.Dequeue();
            }

            _values.Enqueue(value);
        }
    }

    /// <summary>Returns a copy of the samples, oldest first.</summary>
    public float[] Snapshot()
    {
        lock (_lock)
        {
            return _values.ToArray();
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _values.Clear();
        }
    }
}
