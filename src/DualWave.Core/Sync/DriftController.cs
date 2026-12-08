namespace DualWave.Core.Sync;

public sealed class DriftController
{
    private readonly double _kp, _ki, _targetMs, _tauMs, _clamp, _hardResyncMs;
    private double _filteredMs, _integral;
    public DriftController(double targetFillMs, double kp = .0002, double ki = .00001, double clamp = .003, double tauMs = 200, double hardResyncMs = 100)
    { _targetMs = targetFillMs; _kp = kp; _ki = ki; _clamp = clamp; _tauMs = tauMs; _hardResyncMs = hardResyncMs; _filteredMs = targetFillMs; }
    public double Adjustment { get; private set; }
    public bool NeedsResync { get; private set; }
    public double ErrorMs { get; private set; }
    public double Update(double fillMs, double elapsedMs = 20)
    {
        var a = 1 - Math.Exp(-elapsedMs / _tauMs); _filteredMs += (fillMs - _filteredMs) * a;
        ErrorMs = _filteredMs - _targetMs; NeedsResync = Math.Abs(ErrorMs) > _hardResyncMs;
        if (NeedsResync) { _integral = 0; Adjustment = 0; return Adjustment; }
        _integral = Math.Clamp(_integral + ErrorMs * elapsedMs / 1000, -.003 / _ki, .003 / _ki);
        Adjustment = Math.Clamp(_kp * ErrorMs + _ki * _integral, -_clamp, _clamp);
        return Adjustment;
    }
    public void Reset() { _filteredMs = _targetMs; _integral = 0; Adjustment = 0; NeedsResync = false; }
}
