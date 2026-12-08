namespace DualWave.Core.Dsp;

/// <summary>Linkwitz–Riley 4th order crossover (two cascaded Butterworth biquads).</summary>
public sealed class Lr4Crossover
{
    private readonly Biquad _low1 = new(), _low2 = new(), _high1 = new(), _high2 = new();

    public void Set(double fs, double frequency)
    {
        _low1.SetLowPass(fs, frequency); _low2.SetLowPass(fs, frequency);
        _high1.SetHighPass(fs, frequency); _high2.SetHighPass(fs, frequency);
    }

    public void Process(float input, out float low, out float high)
    {
        low = _low2.Process(_low1.Process(input));
        high = _high2.Process(_high1.Process(input));
    }

    public void Reset()
    {
        _low1.Reset(); _low2.Reset(); _high1.Reset(); _high2.Reset();
    }
}
