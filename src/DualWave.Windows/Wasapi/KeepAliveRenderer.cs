using DualWave.Core.Abstractions;

namespace DualWave.Windows.Wasapi;

/// <summary>Low-priority silence-only render stream used to keep cable loopback packets flowing.</summary>
public sealed class KeepAliveRenderer : IDisposable
{
    private readonly WasapiRenderEndpoint _endpoint; private readonly float[] _silence; private readonly int _frames;
    private readonly CancellationTokenSource _stop = new(); private readonly Thread _thread;
    public KeepAliveRenderer(AudioEndpoint cable, int blockMs = 10)
    {
        _endpoint = new WasapiRenderEndpoint(cable, Math.Max(20, blockMs * 2)); _frames = Math.Max(1, cable.Format.SampleRate * blockMs / 1000); _silence = new float[_frames * 2];
        _thread = new Thread(Run) { IsBackground = true, Name = "DualWave cable keep-alive", Priority = ThreadPriority.BelowNormal }; _thread.Start();
    }
    private void Run()
    {
        while (!_stop.IsCancellationRequested)
        {
            try { if (!_endpoint.TryWrite(_silence, _frames, out _)) Thread.Sleep(20); }
            catch (Exception) { Thread.Sleep(100); }
        }
    }
    public void Dispose()
    {
        _stop.Cancel();
        AudioWorkerShutdown.AfterExit(() =>
        {
            _endpoint.Dispose();
            _stop.Dispose();
        }, _thread);
    }
}
