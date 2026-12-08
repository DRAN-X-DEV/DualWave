namespace DualWave.Core.Engine;

/// <summary>Fixed-capacity single-producer/single-consumer diagnostic queue for audio-thread event codes.</summary>
public sealed class AudioLogRing
{
    private readonly AudioLogEntry[] _items; private readonly int _mask; private long _write, _read;
    public AudioLogRing(int capacity = 1024) { var size = 1; while (size < capacity) size <<= 1; _items = new AudioLogEntry[size]; _mask = size - 1; }
    public bool TryWrite(AudioLogEntry value)
    {
        var w = Volatile.Read(ref _write); var r = Volatile.Read(ref _read); if (w - r >= _items.Length) return false;
        _items[(int)w & _mask] = value; Volatile.Write(ref _write, w + 1); return true;
    }
    public bool TryRead(out AudioLogEntry value)
    {
        var r = Volatile.Read(ref _read); if (r >= Volatile.Read(ref _write)) { value = default; return false; }
        value = _items[(int)r & _mask]; Volatile.Write(ref _read, r + 1); return true;
    }
}
public readonly record struct AudioLogEntry(long Timestamp, int EventCode, int OutputIndex, float Value);
