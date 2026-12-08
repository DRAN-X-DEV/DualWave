namespace DualWave.Core.Buffers;

/// <summary>Single-producer/single-consumer float ring. The producer may discard oldest data when full.</summary>
public sealed class SpscRing
{
    private readonly float[] _buffer;
    private readonly int _mask;
    private long _write;
    private long _read;

    public SpscRing(int capacity)
    {
        if (capacity < 2) throw new ArgumentOutOfRangeException(nameof(capacity));
        var size = 1;
        while (size < capacity) size = checked(size << 1);
        _buffer = new float[size]; _mask = size - 1;
    }
    public int Capacity => _buffer.Length;
    public int Count => (int)Math.Min(Capacity, Volatile.Read(ref _write) - Volatile.Read(ref _read));
    public int Write(ReadOnlySpan<float> source, bool overwriteOldest = false)
    {
        var w = Volatile.Read(ref _write); var r = Volatile.Read(ref _read);
        if (overwriteOldest && source.Length > Capacity) { source = source[^Capacity..]; Interlocked.Exchange(ref _read, w); r = w; }
        var available = Capacity - (int)(w - r);
        if (source.Length > available)
        {
            if (!overwriteOldest) source = source[..Math.Max(available, 0)];
            else
            {
                var target = r + source.Length - Math.Max(available, 0);
                while (true) { var observed = Interlocked.CompareExchange(ref _read, target, r); if (observed == r) break; r = observed; available = Capacity - (int)(w - r); target = r + source.Length - Math.Max(available, 0); }
            }
        }
        var count = source.Length;
        for (var i = 0; i < count; i++) _buffer[(int)(w + i) & _mask] = source[i];
        Volatile.Write(ref _write, w + count);
        return count;
    }
    public int Read(Span<float> destination)
    {
        while (true)
        {
            var r = Volatile.Read(ref _read); var w = Volatile.Read(ref _write); var count = Math.Min(destination.Length, (int)Math.Max(0, w - r));
            for (var i = 0; i < count; i++) destination[i] = _buffer[(int)(r + i) & _mask];
            if (Interlocked.CompareExchange(ref _read, r + count, r) == r) return count;
        }
    }
    public void Clear() => Volatile.Write(ref _read, Volatile.Read(ref _write));
}
