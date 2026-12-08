using DualWave.Core.Abstractions;

namespace DualWave.Core.Tests;

internal sealed class FakeCaptureSource(int sampleRate = 48000) : IAudioCaptureSource
{
    private float _value;
    public AudioFormat Format { get; } = new(sampleRate, 2);
    public bool TryRead(Span<float> interleavedStereo, out int frames, out bool silent)
    {
        frames = interleavedStereo.Length / 2; silent = false;
        for (var i = 0; i < interleavedStereo.Length; i += 2) { interleavedStereo[i] = interleavedStereo[i + 1] = _value; _value += .0001f; if (_value > .5f) _value = 0; }
        return true;
    }
    public void Dispose() { }
}

internal sealed class FakeRenderEndpoint(string id) : IRenderEndpoint
{
    public AudioEndpoint Endpoint { get; } = new(id, id, EndpointKind.Other, new AudioFormat(48000, 2), true);
    public bool Connected { get; set; } = true;
    public long FramesWritten { get; private set; }
    public bool TryWrite(ReadOnlySpan<float> interleavedStereo, int frames, out int writtenFrames)
    {
        writtenFrames = Connected ? frames : 0; FramesWritten += writtenFrames; return Connected;
    }
    public void Dispose() { }
}
