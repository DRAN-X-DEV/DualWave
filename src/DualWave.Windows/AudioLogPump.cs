using DualWave.Core.Engine;
using Serilog;

namespace DualWave.Windows;

/// <summary>Drains the lock-free event queue away from real-time threads.</summary>
public sealed class AudioLogPump : IDisposable
{
    private readonly AudioLogRing _ring; private readonly Serilog.ILogger _logger; private readonly CancellationTokenSource _stop = new(); private readonly Task _task;
    public AudioLogPump(AudioLogRing ring, Serilog.ILogger logger) { _ring = ring; _logger = logger; _task = Task.Run(DrainAsync); }
    private async Task DrainAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            var found = false;
            while (_ring.TryRead(out var e)) { found = true; _logger.Information("Audio event {EventCode} on output {OutputIndex}, value {Value} at {Timestamp}", e.EventCode, e.OutputIndex, e.Value, e.Timestamp); }
            if (!found) await Task.Delay(25, _stop.Token).ConfigureAwait(false);
        }
    }
    public void Dispose() { _stop.Cancel(); try { _task.Wait(TimeSpan.FromSeconds(2)); } catch (AggregateException) { } _stop.Dispose(); }
}
