namespace DualWave.Core.Buffers;

public sealed class JitterFifo
{
    private readonly SpscRing _ring;
    public JitterFifo(int capacityFrames) => _ring = new SpscRing(checked(capacityFrames * 2));
    public int CapacitySamples => _ring.Capacity;
    public int FillFrames => _ring.Count / 2;
    public int Write(ReadOnlySpan<float> stereo, bool dropOldest = true) => _ring.Write(stereo, dropOldest) / 2;
    public int Read(Span<float> stereo) => _ring.Read(stereo) / 2;
    public void Clear() => _ring.Clear();
}
