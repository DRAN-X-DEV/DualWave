namespace DualWave.Core.Buffers;

/// <summary>Stereo circular delay with fractional reads and crossfaded tap changes.</summary>
public sealed class DelayLine
{
    private readonly float[] _left, _right;
    private readonly int _mask;
    private int _write;
    private double _delay, _oldDelay;
    private int _fadeRemaining, _fadeLength;
    public DelayLine(int sampleRate, double maxDelaySeconds = .6, double initialDelayMs = 0)
    {
        if (sampleRate <= 0) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        var n = 1; while (n < sampleRate * maxDelaySeconds) n <<= 1;
        _left = new float[n]; _right = new float[n]; _mask = n - 1;
        _delay = Math.Clamp(initialDelayMs * sampleRate / 1000.0, 0, n - 2); _oldDelay = _delay;
    }
    public int CapacityFrames => _left.Length;
    public void SetDelay(double milliseconds, int sampleRate, int crossfadeSamples)
    {
        var next = Math.Clamp(milliseconds * sampleRate / 1000.0, 0, CapacityFrames - 2);
        if (Math.Abs(next - _delay) < 1e-6) return;
        _oldDelay = _delay; _delay = next; _fadeLength = Math.Max(1, crossfadeSamples); _fadeRemaining = _fadeLength;
    }
    public void Process(ReadOnlySpan<float> input, Span<float> output)
    {
        if ((input.Length & 1) != 0 || output.Length < input.Length) throw new ArgumentException("Stereo buffers must contain complete frames.");
        for (var i = 0; i < input.Length; i += 2)
        {
            _left[_write] = input[i]; _right[_write] = input[i + 1];
            var l = Read(_left, _delay); var r = Read(_right, _delay);
            if (_fadeRemaining > 0)
            {
                var t = 1f - (float)_fadeRemaining / _fadeLength;
                var oldL = Read(_left, _oldDelay); var oldR = Read(_right, _oldDelay);
                l = oldL * MathF.Cos(t * MathF.PI / 2) + l * MathF.Sin(t * MathF.PI / 2);
                r = oldR * MathF.Cos(t * MathF.PI / 2) + r * MathF.Sin(t * MathF.PI / 2);
                _fadeRemaining--;
            }
            output[i] = l; output[i + 1] = r; _write = (_write + 1) & _mask;
        }
    }
    private float Read(float[] channel, double delay)
    {
        if (delay < 1e-9) return channel[_write];
        var p = _write - delay; var i0 = (int)Math.Floor(p); var frac = (float)(p - i0);
        return channel[i0 & _mask] * (1 - frac) + channel[(i0 + 1) & _mask] * frac;
    }
}
