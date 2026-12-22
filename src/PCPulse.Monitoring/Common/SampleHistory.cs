// Copyright (c) Microsoft Corporation
// The Microsoft Corporation licenses this file to you under the MIT license.
// Adapted for PC Pulse from PowerToys' Command Palette Performance Monitor
// (microsoft/PowerToys@37b0f11). See THIRD-PARTY-NOTICES.md.

namespace PCPulse.Monitoring;

/// <summary>A fixed-length, thread-safe history of one-second samples, oldest first.</summary>
public sealed class SampleHistory
{
    /// <summary>The number of one-second samples each history keeps: one minute.</summary>
    public const int Length = 60;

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
