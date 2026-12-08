namespace DualWave.Core.Dsp;

/// <summary>Virtual-bass enhancer: low-shelf lift plus filtered tanh harmonics.</summary>
public sealed class BassEnhancer
{
    private readonly Biquad _shelf = new(), _highPass = new(), _lowPass = new();
    private double _drive = 3, _harmonicsGain = .316227766016838; // -10 dB
    private bool _enabled;

    public void Configure(double sampleRate, bool enabled, double drive = 3, double harmonicsDb = -10, double shelfDb = 4)
    {
        _enabled = enabled; _drive = Math.Max(.1, drive); _harmonicsGain = Math.Pow(10, harmonicsDb / 20);
        _shelf.SetLowShelf(sampleRate, 100, shelfDb);
        _highPass.SetHighPass(sampleRate, 120); _lowPass.SetLowPass(sampleRate, 300);
        _shelf.Reset(); _highPass.Reset(); _lowPass.Reset();
    }

    public float Process(float input)
    {
        if (!_enabled) return 0;
        var low = _shelf.Process(input);
        var saturated = (float)(Math.Tanh(_drive * input) / Math.Tanh(_drive));
        var harmonics = _lowPass.Process(_highPass.Process(saturated));
        return low + (float)_harmonicsGain * harmonics;
    }
}
