namespace DualWave.Core.Dsp;

/// <summary>Reduction-only leveler using a 3-second K-weighted energy window and slow gain smoothing.</summary>
public sealed class ShortTermLoudnessLeveler
{
    private readonly int _sampleRate;
    private readonly double[] _window;
    private readonly Biquad[] _highPass = [new(), new()];
    private readonly Biquad[] _highShelf = [new(), new()];
    private int _position;
    private int _count;
    private double _energy;
    private double _gain = 1;

    public ShortTermLoudnessLeveler(int sampleRate)
    {
        _sampleRate = sampleRate;
        _window = new double[sampleRate * 3];
        foreach (var filter in _highPass) filter.SetHighPass(sampleRate, 38.135, .5003);
        foreach (var filter in _highShelf) filter.SetHighShelf(sampleRate, 1681.974, 4.0, .707);
    }

    public double GainReductionDb => 20 * Math.Log10(Math.Max(1e-9, _gain));
    public double ShortTermLufs { get; private set; } = -120;

    public void Reset()
    {
        Array.Clear(_window);
        foreach (var filter in _highPass) filter.Reset();
        foreach (var filter in _highShelf) filter.Reset();
        _position = _count = 0;
        _energy = 0;
        _gain = 1;
        ShortTermLufs = -120;
    }

    public void Process(Span<float> stereo, int frames)
    {
        for (var frame = 0; frame < frames; frame++)
        {
            var i = frame * 2;
            var left = _highShelf[0].Process(_highPass[0].Process(stereo[i]));
            var right = _highShelf[1].Process(_highPass[1].Process(stereo[i + 1]));
            var sampleEnergy = (left * left + right * right) * .5;
            _energy -= _window[_position];
            _window[_position] = sampleEnergy;
            _energy += sampleEnergy;
            _position = (_position + 1) % _window.Length;
            _count = Math.Min(_count + 1, _window.Length);

            var meanSquare = _energy / Math.Max(1, _count);
            ShortTermLufs = meanSquare <= 1e-12 ? -120 : -.691 + 10 * Math.Log10(meanSquare);
            var desiredDb = ShortTermLufs <= -60 ? 0 : -Math.Clamp((ShortTermLufs + 26) * (2.0 / 3.0), 0, 18);
            var desiredGain = Math.Pow(10, desiredDb / 20);
            var timeMs = desiredGain < _gain ? 300 : 1500;
            var coefficient = Math.Exp(-1.0 / (timeMs * .001 * _sampleRate));
            _gain = coefficient * _gain + (1 - coefficient) * desiredGain;
            stereo[i] *= (float)_gain;
            stereo[i + 1] *= (float)_gain;
        }
    }
}
