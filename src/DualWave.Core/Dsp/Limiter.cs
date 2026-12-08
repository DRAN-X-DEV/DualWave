namespace DualWave.Core.Dsp;

/// <summary>
/// Lookahead limiter. The signal is delayed by the lookahead; gain attack is instantaneous on the
/// delayed sample so the ceiling can never be exceeded, release is smooth. Latency is exposed for PDC.
/// </summary>
public sealed class Limiter
{
    private readonly float[][] _delay;
    private readonly int _lookahead;
    private int _position;
    private double _gain = 1;
    private double _ceiling = .9440608762859234; // -0.5 dBFS
    private double _releaseCoef;

    public Limiter(int sampleRate, double lookaheadMs = 3, double releaseMs = 80)
    {
        _lookahead = Math.Max(1, (int)(sampleRate * lookaheadMs / 1000));
        _delay = [new float[_lookahead], new float[_lookahead]];
        _releaseCoef = 1 - Math.Exp(-1 / (Math.Max(1, releaseMs) * .001 * sampleRate));
    }

    public int LatencySamples => _lookahead;

    public void Configure(double ceilingDb, double sampleRate, double releaseMs = 80)
    {
        _ceiling = Math.Pow(10, ceilingDb / 20);
        _releaseCoef = 1 - Math.Exp(-1 / (Math.Max(1, releaseMs) * .001 * sampleRate));
    }

    public void Reset()
    {
        Array.Clear(_delay[0]); Array.Clear(_delay[1]);
        _position = 0; _gain = 1;
    }

    public void Process(Span<float> interleaved, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            var i = frame * 2;
            var left = _delay[0][_position];
            var right = _delay[1][_position];
            _delay[0][_position] = float.IsFinite(interleaved[i]) ? interleaved[i] : 0;
            _delay[1][_position] = float.IsFinite(interleaved[i + 1]) ? interleaved[i + 1] : 0;
            var peak = Math.Max(Math.Abs(left), Math.Abs(right));
            var target = peak > _ceiling ? _ceiling / peak : 1;
            if (target < _gain) _gain = target;
            else _gain += (target - _gain) * _releaseCoef;
            interleaved[i] = (float)Math.Clamp(left * _gain, -.999, .999);
            interleaved[i + 1] = (float)Math.Clamp(right * _gain, -.999, .999);
            if (++_position == _lookahead) _position = 0;
        }
    }
}
