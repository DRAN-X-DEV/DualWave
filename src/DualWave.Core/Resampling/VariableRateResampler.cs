namespace DualWave.Core.Resampling;

/// <summary>Precomputed 64-tap, 512-phase windowed-sinc stereo resampler.</summary>
public sealed class VariableRateResampler
{
    private const int Taps = 64, Phases = 512;
    private readonly float[] _table = new float[Taps * (Phases + 1)];
    private readonly float[] _left = new float[1 << 16], _right = new float[1 << 16];
    private long _write;
    private double _position;
    public VariableRateResampler(int inputRate, int outputRate, double cutoffFactor = .46, double kaiserBeta = 8)
    {
        if (inputRate <= 0 || outputRate <= 0) throw new ArgumentOutOfRangeException();
        InputRate = inputRate; OutputRate = outputRate;
        var cutoff = cutoffFactor * Math.Min(1, (double)outputRate / inputRate);
        var denom = BesselI0(kaiserBeta);
        for (var phase = 0; phase <= Phases; phase++)
        {
            var frac = (double)phase / Phases; double sum = 0;
            for (var tap = 0; tap < Taps; tap++)
            {
                var x = tap - 31 - frac;
                // cutoff is in cycles per sample (Nyquist is 0.5).
                var sinc = Math.Abs(x) < 1e-12 ? 2 * cutoff : Math.Sin(2 * Math.PI * cutoff * x) / (Math.PI * x);
                var z = (2.0 * tap / (Taps - 1)) - 1;
                var win = BesselI0(kaiserBeta * Math.Sqrt(Math.Max(0, 1 - z * z))) / denom;
                var v = sinc * win; _table[phase * Taps + tap] = (float)v; sum += v;
            }
            for (var tap = 0; tap < Taps; tap++) _table[phase * Taps + tap] /= (float)sum;
        }
        _position = 31;
    }
    public int InputRate { get; }
    public int OutputRate { get; }
    public double BaseRatio => (double)InputRate / OutputRate;
    public int MaximumOutputFrames(int inputFrames) =>
        checked((int)Math.Ceiling(inputFrames / (BaseRatio * .997)) + 1);
    public int Process(ReadOnlySpan<float> inputStereo, Span<float> outputStereo, double adjustment = 0)
    {
        if ((inputStereo.Length & 1) != 0 || (outputStereo.Length & 1) != 0) throw new ArgumentException("Stereo buffers must contain full frames.");
        var frames = inputStereo.Length / 2;
        for (var i = 0; i < frames; i++) { _left[(int)_write & 65535] = inputStereo[i * 2]; _right[(int)_write & 65535] = inputStereo[i * 2 + 1]; _write++; }
        var step = BaseRatio * (1 + Math.Clamp(adjustment, -.003, .003)); var outFrames = 0;
        var max = outputStereo.Length / 2;
        while (outFrames < max && _position + 32 < _write)
        {
            var center = (long)Math.Floor(_position); var phasePosition = (_position - center) * Phases;
            var phase = (int)phasePosition; var phaseBlend = (float)(phasePosition - phase);
            double l = 0, r = 0; var tableA = phase * Taps; var tableB = (phase + 1) * Taps;
            for (var tap = 0; tap < Taps; tap++)
            {
                var index = center + tap - 31; var coeff = _table[tableA + tap] + (_table[tableB + tap] - _table[tableA + tap]) * phaseBlend;
                l += _left[(int)index & 65535] * coeff; r += _right[(int)index & 65535] * coeff;
            }
            outputStereo[outFrames * 2] = (float)l; outputStereo[outFrames * 2 + 1] = (float)r;
            outFrames++; _position += step;
        }
        return outFrames;
    }
    private static double BesselI0(double x)
    {
        var y = x * x / 4; double sum = 1, term = 1;
        for (var k = 1; k < 24; k++) { term *= y / (k * k); sum += term; if (term < sum * 1e-16) break; }
        return sum;
    }
}
