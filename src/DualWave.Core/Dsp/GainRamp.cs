namespace DualWave.Core.Dsp;

/// <summary>Linear gain ramp used for click-free volume, mute, and role changes.</summary>
public sealed class GainRamp
{
    private readonly int _length;
    private double _current = 1, _target = 1, _step;
    private int _remaining;

    public GainRamp(int sampleRate, double rampMs = 10)
    {
        _length = Math.Max(1, (int)(sampleRate * rampMs / 1000));
        _step = 0;
    }

    public double Current => _current;
    public bool IsRamping => _remaining > 0;

    public void SetTarget(double target)
    {
        target = Math.Clamp(target, 0, 4);
        if (Math.Abs(target - _target) < 1e-9) return;
        _target = target;
        _step = (_target - _current) / _length;
        _remaining = _length;
    }

    public void Snap(double value)
    {
        _current = _target = Math.Clamp(value, 0, 4);
        _remaining = 0;
    }

    public float Next()
    {
        if (_remaining > 0)
        {
            _current += _step;
            if (--_remaining == 0) _current = _target;
        }
        return (float)_current;
    }
}
