using DualWave.Core.Engine;
using Xunit;
using Xunit.Abstractions;

namespace DualWave.Core.Tests;

public sealed class BalancedPlaybackTests(ITestOutputHelper log)
{
    [Fact]
    public void Rapid_gain_and_balance_changes_keep_samples_finite_and_bounded()
    {
        const int frames = 480;
        var engine = new AudioEngine(48000, frames);
        var input = new float[frames * 2];
        for (var i = 0; i < input.Length; i++)
            input[i] = MathF.Sin(i * 0.11f);

        for (var block = 0; block < 500; block++)
        {
            var output = new OutputParams(VolumePct: block % 151, Mute: block % 7 == 0, Balance: (block % 21 - 10) / 10.0);
            engine.Publish(new EngineParams(Preset: "Balanced", Laptop: output, Bluetooth: output));
            engine.Process(input);
            foreach (var channel in engine.Outputs)
                foreach (var sample in channel)
                    Assert.InRange(sample, -1f, 1f);
        }
    }

    [Fact]
    public void Right_balance_attenuates_only_the_selected_left_channel()
    {
        const int frames = 480;
        var engine = new AudioEngine(48000, frames);
        engine.Publish(new EngineParams(Preset: "Balanced", Laptop: new OutputParams(Balance: 1)));
        var input = Enumerable.Repeat(0.1f, 2 * frames).ToArray();
        for (var block = 0; block < 30; block++) engine.Process(input);
        Assert.Equal(0f, engine.Outputs[0][0]);
        Assert.Equal(0.1f, engine.Outputs[0][1], 5);
        Assert.Equal(0.1f, engine.Outputs[1][0], 5);
    }

    [Fact]
    public void Unity_preserves_low_frequency_stereo_on_each_output()
    {
        const int frames = 4800;
        var engine = new AudioEngine(48000, frames);
        engine.Publish(new EngineParams(Preset: "Balanced"));
        var input = new float[frames * 2];
        for (int i = 0; i < frames; i++)
        {
            input[2 * i] = (float)(0.1 * Math.Sin(2 * Math.PI * 50 * i / 48000));
            input[2 * i + 1] = -input[2 * i];
        }
        for (int block = 0; block < 6; block++) engine.Process(input);
        foreach (var output in engine.Outputs)
            log.WriteLine($"Output peak: {output.Max(Math.Abs):F6}");
        foreach (var output in engine.Outputs)
            for (int i = engine.LatencySamples; i < frames; i++)
                for (int channel = 0; channel < 2; channel++)
                    Assert.InRange(Math.Abs(output[2 * i + channel] -
                        input[2 * (i - engine.LatencySamples) + channel]), 0, 0.00001);
    }
}
