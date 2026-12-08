namespace DualWave.Core.Dsp;

/// <summary>RBJ cookbook biquad, transposed direct form II, double state.</summary>
public sealed class Biquad
{
    private double _b0 = 1, _b1, _b2, _a1, _a2, _z1, _z2;

    public void Reset() => _z1 = _z2 = 0;

    public void SetLowPass(double fs, double frequency, double q = 0.7071067811865476)
    {
        var w = 2 * Math.PI * Math.Clamp(frequency, 1, fs * .49) / fs;
        var cos = Math.Cos(w); var alpha = Math.Sin(w) / (2 * q);
        Set((1 - cos) / 2, 1 - cos, (1 - cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
    }

    public void SetHighPass(double fs, double frequency, double q = 0.7071067811865476)
    {
        var w = 2 * Math.PI * Math.Clamp(frequency, 1, fs * .49) / fs;
        var cos = Math.Cos(w); var alpha = Math.Sin(w) / (2 * q);
        Set((1 + cos) / 2, -(1 + cos), (1 + cos) / 2, 1 + alpha, -2 * cos, 1 - alpha);
    }

    public void SetPeaking(double fs, double frequency, double q, double gainDb)
    {
        var a = Math.Pow(10, gainDb / 40);
        var w = 2 * Math.PI * Math.Clamp(frequency, 1, fs * .49) / fs;
        var cos = Math.Cos(w); var alpha = Math.Sin(w) / (2 * q);
        Set(1 + alpha * a, -2 * cos, 1 - alpha * a, 1 + alpha / a, -2 * cos, 1 - alpha / a);
    }

    public void SetLowShelf(double fs, double frequency, double gainDb, double slope = 1)
    {
        var a = Math.Pow(10, gainDb / 40);
        var w = 2 * Math.PI * Math.Clamp(frequency, 1, fs * .49) / fs;
        var cos = Math.Cos(w); var sin = Math.Sin(w);
        var alpha = sin / 2 * Math.Sqrt((a + 1 / a) * (1 / slope - 1) + 2);
        var twoSqrtAAlpha = 2 * Math.Sqrt(a) * alpha;
        Set(a * ((a + 1) - (a - 1) * cos + twoSqrtAAlpha),
            2 * a * ((a - 1) - (a + 1) * cos),
            a * ((a + 1) - (a - 1) * cos - twoSqrtAAlpha),
            (a + 1) + (a - 1) * cos + twoSqrtAAlpha,
            -2 * ((a - 1) + (a + 1) * cos),
            (a + 1) + (a - 1) * cos - twoSqrtAAlpha);
    }

    public void SetHighShelf(double fs, double frequency, double gainDb, double slope = 1)
    {
        var a = Math.Pow(10, gainDb / 40);
        var w = 2 * Math.PI * Math.Clamp(frequency, 1, fs * .49) / fs;
        var cos = Math.Cos(w); var sin = Math.Sin(w);
        var alpha = sin / 2 * Math.Sqrt((a + 1 / a) * (1 / slope - 1) + 2);
        var twoSqrtAAlpha = 2 * Math.Sqrt(a) * alpha;
        Set(a * ((a + 1) + (a - 1) * cos + twoSqrtAAlpha),
            -2 * a * ((a - 1) + (a + 1) * cos),
            a * ((a + 1) + (a - 1) * cos - twoSqrtAAlpha),
            (a + 1) - (a - 1) * cos + twoSqrtAAlpha,
            2 * ((a - 1) - (a + 1) * cos),
            (a + 1) - (a - 1) * cos - twoSqrtAAlpha);
    }

    private void Set(double b0, double b1, double b2, double a0, double a1, double a2)
    {
        _b0 = b0 / a0; _b1 = b1 / a0; _b2 = b2 / a0; _a1 = a1 / a0; _a2 = a2 / a0;
    }

    public float Process(float input)
    {
        var x = (double)input;
        var y = _b0 * x + _z1;
        _z1 = _b1 * x - _a1 * y + _z2;
        _z2 = _b2 * x - _a2 * y;
        if (Math.Abs(_z1) < 1e-20) _z1 = 0;
        if (Math.Abs(_z2) < 1e-20) _z2 = 0;
        return (float)y;
    }

    /// <summary>Analytic magnitude response for tests.</summary>
    public double MagnitudeAt(double fs, double frequency)
    {
        var w = 2 * Math.PI * frequency / fs;
        var z1 = new System.Numerics.Complex(Math.Cos(-w), Math.Sin(-w));
        var z2 = z1 * z1;
        var numerator = _b0 + _b1 * z1 + _b2 * z2;
        var denominator = 1 + _a1 * z1 + _a2 * z2;
        return System.Numerics.Complex.Abs(numerator / denominator);
    }
}
