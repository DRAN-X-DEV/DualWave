using DualWave.Core.Engine;
using DualWave.Core.Resampling;

namespace DualWave.Core.Tests;

public class AudioStabilityTests
{
    [Theory]
    [InlineData(44100, 96000)]
    [InlineData(48000, 192000)]
    [InlineData(96000, 44100)]
    public void Render_blocks_keep_up_with_the_output_sample_rate(int inputRate, int outputRate)
    {
        var resampler = new VariableRateResampler(inputRate, outputRate);
        var frames = inputRate / 100;
        var input = new float[frames * 2];
        var output = new float[resampler.MaximumOutputFrames(frames) * 2];
        const double adjustment = -.003;
        var total = 0;
        for (var i = 0; i < 200; i++)
            total += resampler.Process(input, output, adjustment);
        var expected = (200 * frames - 63) / (resampler.BaseRatio * (1 + adjustment));
        Assert.InRange(total, expected - 2, expected + 2);
    }

    [Fact]
    public void Resampling_preserves_audible_high_frequencies_at_the_same_rate()
    {
        var resampler = new VariableRateResampler(48000, 48000);
        var input = new float[9600];
        for (var i = 0; i < input.Length / 2; i++)
            input[2 * i] = input[2 * i + 1] = (float)Math.Sin(2 * Math.PI * 16000 * i / 48000);
        var output = new float[input.Length];
        var frames = resampler.Process(input, output);
        var power = 0.0;
        for (var i = 128; i < frames; i++)
            power += output[2 * i] * output[2 * i];
        Assert.InRange(Math.Sqrt(power / (frames - 128)), .65, .76);
    }

    [Theory]
    [InlineData(170, 60, 50, 50, 10)]
    [InlineData(100, 60, 50, 50, 0)]
    public void Estimated_mirror_delay_accounts_for_software_queues(
        double native, double fifo, double queue, double render, double expected) =>
        Assert.Equal(expected, RoutingPlan.EstimateMirrorDelay(native, fifo, queue, render));
}
