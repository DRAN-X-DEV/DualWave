using DualWave.Core.Abstractions;

namespace DualWave.Windows.Capture;

/// <summary>Render endpoint that accepts and discards audio. Used in Lite mode where Windows
/// plays to the Bluetooth speaker natively and DualWave only renders the delayed laptop copy.</summary>
public sealed class NullRenderEndpoint : IRenderEndpoint
{
    public AudioEndpoint Endpoint { get; }
    public AudioFormat InputFormat => Endpoint.Format;
    public bool IsFaulted => false;
    public Exception? Fault => null;
    public bool IsSilentSink => true;

    public NullRenderEndpoint(AudioEndpoint endpoint) => Endpoint = endpoint;

    public bool TryWrite(ReadOnlySpan<float> interleavedStereo, int frames, out int writtenFrames)
    {
        writtenFrames = frames;
        return true;
    }

    public void Flush() { }
    public void Dispose() { }
}

/// <summary>Uses a real renderer for ordinary outputs and discards the native-Bluetooth Lite path.</summary>
public sealed class LiteRendererFactory : DualWave.Core.Engine.IRenderEndpointFactory
{
    private readonly DualWave.Core.Engine.IRenderEndpointFactory _inner;
    public LiteRendererFactory(DualWave.Core.Engine.IRenderEndpointFactory inner) => _inner = inner;

    public IRenderEndpoint Create(AudioEndpoint endpoint, DualWave.Core.Engine.RenderStrategy strategy, int latencyMs) =>
        endpoint.Id.EndsWith("|null", StringComparison.OrdinalIgnoreCase)
            ? new NullRenderEndpoint(endpoint)
            : _inner.Create(endpoint, strategy, latencyMs);
}
