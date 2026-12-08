using DualWave.Core.Dsp;
using Xunit;

namespace DualWave.Core.Tests;

public sealed class LimiterSafetyTests
{
    [Fact]
    public void Invalid_samples_do_not_escape_or_poison_following_audio()
    {
        var limiter = new Limiter(48000);
        var samples = new float[1024];
        Array.Fill(samples, 0.2f);
        samples[0] = float.NaN;
        samples[1] = float.PositiveInfinity;

        limiter.Process(samples, samples.Length / 2);

        var delayed = limiter.LatencySamples * 2;
        Assert.Equal(0f, samples[delayed]);
        Assert.Equal(0f, samples[delayed + 1]);
        Assert.Equal(0.2f, samples[delayed + 2]);
        Assert.All(samples, sample => Assert.True(float.IsFinite(sample)));
    }
}
