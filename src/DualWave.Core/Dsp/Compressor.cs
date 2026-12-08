namespace DualWave.Core.Dsp;

/// <summary>Linked feed-forward compressor with a soft knee and optional auto makeup.</summary>
public sealed class Compressor
{
    private double _sampleRate = 48_000, _thresholdDb = -32, _ratio = 4, _kneeDb = 6;
    private double _attackCoef, _releaseCoef, _makeupDb;
    private double _reductionDb;
    private bool _enabled;

    public double GainReductionDb => _reductionDb;

    public void Configure(double sampleRate, bool enabled, double thresholdDb = -32, double ratio = 4, double kneeDb = 6,
        double attackMs = 8, double releaseMs = 250, bool autoMakeup = true, double makeupFactor = .6)
    {
        _sampleRate = sampleRate; _enabled = enabled;
        _thresholdDb = thresholdDb; _ratio = Math.Max(1, ratio); _kneeDb = Math.Max(0, kneeDb);
        _attackCoef = 1 - Math.Exp(-1 / (Math.Max(.1, attackMs) * .001 * sampleRate));
        _releaseCoef = 1 - Math.Exp(-1 / (Math.Max(1, releaseMs) * .001 * sampleRate));
        _makeupDb = autoMakeup ? Math.Min(12, makeupFactor * -thresholdDb * (1 - 1 / _ratio)) : 0;
        if (!enabled) { _reductionDb = 0; }
    }

    public void Reset() => _reductionDb = 0;

    public void Process(Span<float> interleaved, int frames)
    {
        if (!_enabled) return;
        for (var frame = 0; frame < frames; frame++)
        {
            var i = frame * 2;
            var peak = Math.Max(Math.Abs(interleaved[i]), Math.Abs(interleaved[i + 1]));
            var levelDb = 20 * Math.Log10(Math.Max(peak, 1e-12));
            var target = StaticReduction(levelDb);
            var coefficient = target < _reductionDb ? _attackCoef : _releaseCoef;
            _reductionDb += (target - _reductionDb) * coefficient;
            var gain = (float)Math.Pow(10, (_reductionDb + _makeupDb) / 20);
            interleaved[i] *= gain; interleaved[i + 1] *= gain;
        }
    }

    public double StaticReduction(double levelDb)
    {
        var x = levelDb;
        var t = _thresholdDb; var w = _kneeDb; var r = _ratio;
        if (w <= 0) return x <= t ? 0 : (1 / r - 1) * (x - t);
        if (2 * (x - t) < -w) return 0;
        if (2 * Math.Abs(x - t) <= w) return (1 / r - 1) * Math.Pow(x - t + w / 2, 2) / (2 * w);
        return (1 / r - 1) * (x - t);
    }
}
