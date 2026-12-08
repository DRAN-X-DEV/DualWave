namespace DualWave.Core.Engine;

public readonly record struct MeterValues(float Peak, float Rms, float Hold);

/// <summary>Post-limiter meters written by the audio thread and read by the UI timer.</summary>
public sealed class MeterBank
{
    public const int Paths = 3; // laptop, Bluetooth, master input
    private readonly float[] _peak = new float[Paths];
    private readonly float[] _rms = new float[Paths];
    private readonly float[] _hold = new float[Paths];
    private readonly long[] _holdUntil = new long[Paths];
    private readonly long[] _lastUpdate = new long[Paths];
    private readonly double _sampleRate;

    public MeterBank(int sampleRate) => _sampleRate = sampleRate;

    public void Update(int path, ReadOnlySpan<float> interleaved, int frames, long nowMs)
    {
        if ((uint)path >= Paths || frames <= 0) return;
        double sum = 0; var peak = 0f;
        for (var i = 0; i < frames * 2; i++)
        {
            var value = Math.Abs(interleaved[i]);
            if (value > peak) peak = value;
            sum += value * value;
        }
        var blockRms = (float)Math.Sqrt(sum / (frames * 2));
        var elapsed = Math.Max(1, nowMs - _lastUpdate[path]);
        _lastUpdate[path] = nowMs;
        var alpha = 1 - Math.Exp(-elapsed / 300.0);
        var rms = (float)(_rms[path] + (blockRms - _rms[path]) * alpha);
        var hold = _hold[path];
        if (peak >= hold) { hold = peak; _holdUntil[path] = nowMs + 1500; }
        else if (nowMs > _holdUntil[path]) hold = (float)(hold * Math.Pow(10, -20.0 / 20 * elapsed / 1000));
        Volatile.Write(ref _peak[path], peak);
        Volatile.Write(ref _rms[path], rms);
        Volatile.Write(ref _hold[path], hold);
    }

    public MeterValues Read(int path) => (uint)path >= Paths
        ? new MeterValues()
        : new MeterValues(Volatile.Read(ref _peak[path]), Volatile.Read(ref _rms[path]), Volatile.Read(ref _hold[path]));
}
