using DualWave.Core.Dsp;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);

[MemoryDiagnoser]
public class AudioDspBenchmarks
{
    private const int Frames = 480;
    private readonly float[] _block = new float[Frames * 2];
    private readonly Biquad _left = new();
    private readonly Biquad _right = new();
    private readonly Limiter _limiter = new(48_000);

    [GlobalSetup]
    public void Setup()
    {
        _left.SetLowPass(48_000, 3_000);
        _right.SetLowPass(48_000, 3_000);
        for (var frame = 0; frame < Frames; frame++)
        {
            var sample = 0.25f * MathF.Sin(2 * MathF.PI * 440 * frame / 48_000);
            _block[frame * 2] = sample;
            _block[frame * 2 + 1] = sample;
        }
    }

    [Benchmark(Baseline = true, Description = "Biquad stereo block (480 frames)")]
    public void BiquadStereoBlock()
    {
        for (var i = 0; i < _block.Length; i += 2)
        {
            _block[i] = _left.Process(_block[i]);
            _block[i + 1] = _right.Process(_block[i + 1]);
        }
    }

    [Benchmark(Description = "Lookahead limiter block (480 frames)")]
    public void LimiterBlock() => _limiter.Process(_block, Frames);
}
