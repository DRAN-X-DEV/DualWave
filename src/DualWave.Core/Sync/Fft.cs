using System.Numerics;

namespace DualWave.Core.Sync;

/// <summary>In-place radix-2 complex FFT used only by calibration.</summary>
public static class Fft
{
    public static void Transform(Complex[] data, bool inverse = false)
    {
        var n = data.Length;
        if (n == 0 || (n & (n - 1)) != 0) throw new ArgumentException("FFT length must be a power of two.", nameof(data));
        for (int i = 1, j = 0; i < n; i++)
        {
            var bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (data[i], data[j]) = (data[j], data[i]);
        }
        for (var length = 2; length <= n; length <<= 1)
        {
            var angle = 2 * Math.PI / length * (inverse ? 1 : -1);
            var wLength = new Complex(Math.Cos(angle), Math.Sin(angle));
            for (var i = 0; i < n; i += length)
            {
                var w = Complex.One;
                for (var j = 0; j < length / 2; j++)
                {
                    var u = data[i + j]; var v = data[i + j + length / 2] * w;
                    data[i + j] = u + v; data[i + j + length / 2] = u - v;
                    w *= wLength;
                }
            }
        }
        if (!inverse) return;
        for (var i = 0; i < n; i++) data[i] /= n;
    }

    public static int NextPowerOfTwo(int value)
    {
        var n = 1; while (n < value) n <<= 1; return n;
    }

    /// <summary>Returns the circular cross-correlation of recording and template.</summary>
    public static double[] CrossCorrelate(float[] recording, float[] template, int fftSize)
    {
        var a = new Complex[fftSize]; var b = new Complex[fftSize];
        for (var i = 0; i < recording.Length; i++) a[i] = recording[i];
        for (var i = 0; i < template.Length; i++) b[i] = template[i];
        Transform(a); Transform(b);
        for (var i = 0; i < fftSize; i++) a[i] *= Complex.Conjugate(b[i]);
        Transform(a, inverse: true);
        var result = new double[fftSize];
        for (var i = 0; i < fftSize; i++) result[i] = a[i].Real;
        return result;
    }
}
