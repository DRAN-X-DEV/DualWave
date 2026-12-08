using DualWave.Core.Abstractions;

namespace DualWave.Windows.Wasapi;

/// <summary>The existing push-based WASAPI loop, kept optional behind <c>"renderer": "custom"</c>.</summary>
public sealed class CustomWasapiRenderer : IRenderEndpoint
{
    private readonly WasapiRenderEndpoint _inner;
    public CustomWasapiRenderer(AudioEndpoint endpoint, int bufferMs = 50) => _inner = new WasapiRenderEndpoint(endpoint, bufferMs);
    public AudioEndpoint Endpoint => _inner.Endpoint;
    public AudioFormat InputFormat => _inner.Endpoint.Format;
    public bool TryWrite(ReadOnlySpan<float> interleavedStereo, int frames, out int writtenFrames) => _inner.TryWrite(interleavedStereo, frames, out writtenFrames);
    public void Dispose() => _inner.Dispose();
}
