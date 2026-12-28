using PCPulse.Monitoring;

namespace PCPulse.Charts;

/// <summary>
/// A step graph is flat for each second, and the monitor samples more often than that. This
/// turns a history of samples into the seconds a graph draws.
/// </summary>
public static class StepSeconds
{
    /// <summary>The number of seconds a graph is wide: one minute.</summary>
    public const int Count = SampleHistory.Length / SampleHistory.PerSecond;

    /// <summary>
    /// How many samples of the newest second have been taken, from the number of samples taken
    /// so far: 1 for the first sample of a second, up to <see cref="SampleHistory.PerSecond"/>.
    /// </summary>
    public static int NewestSamples(long sampleCount) =>
        sampleCount <= 0 ? SampleHistory.PerSecond : (int)((sampleCount - 1) % SampleHistory.PerSecond) + 1;

    /// <summary>
    /// Returns one value for each second, oldest first, at most <see cref="Count"/> of them. A
    /// second that is over is the average of its samples, which for a percentage or a rate is
    /// what was true of that second. The newest second is its latest sample, so that the end of
    /// the graph is the reading shown beside it.
    /// </summary>
    /// <param name="samples">The samples, oldest first.</param>
    /// <param name="newestSamples">How many of them belong to the newest second, see <see cref="NewestSamples"/>.</param>
    public static float[] From(IReadOnlyList<float> samples, int newestSamples)
    {
        if (samples.Count == 0)
        {
            return [];
        }

        newestSamples = Math.Clamp(newestSamples, 1, Math.Min(SampleHistory.PerSecond, samples.Count));
        var older = samples.Count - newestSamples;
        var seconds = Math.Min(Count, 1 + ((older + SampleHistory.PerSecond - 1) / SampleHistory.PerSecond));
        var values = new float[seconds];
        values[^1] = samples[^1];

        // The seconds before it, newest first; the oldest may have lost samples off the history's end.
        var end = older;
        for (var i = seconds - 2; i >= 0; i--)
        {
            var start = Math.Max(0, end - SampleHistory.PerSecond);
            double sum = 0;
            var counted = 0;
            for (var k = start; k < end; k++)
            {
                if (float.IsFinite(samples[k]))
                {
                    sum += samples[k];
                    counted++;
                }
            }

            values[i] = counted > 0 ? (float)(sum / counted) : float.NaN;
            end = start;
        }

        return values;
    }
}
