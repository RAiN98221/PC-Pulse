using System.Diagnostics;
using System.IO.Pipes;

namespace PCPulse.Monitoring;

/// <summary>
/// The dashboard's end of the pipe the administrator part writes its readings to. The
/// dashboard makes the pipe, for its own user only, and only ever reads from it: nothing the
/// dashboard does reaches the administrator part, and nothing that part sends is used unless
/// it is a line <see cref="SensorWire"/> accepts.
/// </summary>
public sealed class ElevatedSensorFeed : IElevatedReadings, IDisposable
{
    private readonly ElevatedReadingTable _table;
    private readonly CancellationTokenSource _stop = new();
    private readonly NamedPipeServerStream _pipe;
    private readonly ManualResetEventSlim _settled = new(false);
    private volatile bool _connected;
    private volatile bool _closing;

    public ElevatedSensorFeed()
    {
        var started = Stopwatch.GetTimestamp();
        _table = new(() => Stopwatch.GetElapsedTime(started));
        PipeName = "PCPulse.Sensors." + Guid.NewGuid().ToString("N");
        _pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        _ = Task.Run(ListenAsync);
    }

    /// <summary>Gets the pipe's name, which the administrator part is started with.</summary>
    public string PipeName { get; }

    public bool IsConnected => _connected;

    /// <summary>Gets whether the administrator part was connected and has gone.</summary>
    public bool HasEnded { get; private set; }

    /// <summary>Raised, on another thread, when the administrator part goes away while the dashboard still listens.</summary>
    public event EventHandler? Ended;

    /// <summary>Waits for the administrator part to connect; false if it has not by then, or has already gone.</summary>
    public bool WaitForConnection(TimeSpan timeout) => _settled.Wait(timeout) && _connected;

    public bool TryGet(TemperatureSensorKind kind, int index, out ElevatedReading reading)
    {
        reading = default;
        return _connected && _table.TryGet(kind, index, out reading);
    }

    public bool TryGetFan(int index, out int rpm)
    {
        rpm = 0;
        return _connected && _table.TryGetFan(index, out rpm);
    }

    public void Dispose()
    {
        _closing = true;
        _stop.Cancel();
        _pipe.Dispose();
        _stop.Dispose();
    }

    private async Task ListenAsync()
    {
        try
        {
            await _pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
            _connected = true;
            _settled.Set();

            // Lines are put together by hand so that a sender can't make this grow without end.
            var buffer = new byte[256];
            var line = new char[SensorWire.MaxLineLength];
            var length = 0;
            var tooLong = false;
            while (true)
            {
                var read = await _pipe.ReadAsync(buffer, _stop.Token).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                for (var i = 0; i < read; i++)
                {
                    var c = (char)buffer[i];
                    if (c == '\n')
                    {
                        if (!tooLong)
                        {
                            _table.Accept(line.AsSpan(0, length));
                        }

                        length = 0;
                        tooLong = false;
                    }
                    else if (c != '\r')
                    {
                        if (length < line.Length)
                        {
                            line[length++] = c;
                        }
                        else
                        {
                            tooLong = true;
                        }
                    }
                }
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // Closed, by either end.
        }
        finally
        {
            var wasConnected = _connected;
            HasEnded = wasConnected;
            _connected = false;
            _table.Clear();
            _settled.Set();
            if (wasConnected && !_closing)
            {
                Ended?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}
