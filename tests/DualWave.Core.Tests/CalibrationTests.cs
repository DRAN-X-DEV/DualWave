using System.Numerics;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Core.Sync;
using FluentAssertions;

namespace DualWave.Core.Tests;

public class CalibrationTests
{
    private const int Rate = 48_000;

    [Fact]
    public void Fft_round_trips_complex_data()
    {
        var random = new Random(11);
        var original = new Complex[1024];
        for (var i = 0; i < original.Length; i++) original[i] = new Complex(random.NextDouble() * 2 - 1, random.NextDouble() * 2 - 1);
        var data = (Complex[])original.Clone();
        Fft.Transform(data);
        Fft.Transform(data, inverse: true);
        for (var i = 0; i < data.Length; i++)
        {
            data[i].Real.Should().BeApproximately(original[i].Real, 1e-9);
            data[i].Imaginary.Should().BeApproximately(original[i].Imaginary, 1e-9);
        }
    }

    [Fact]
    public void Cross_correlation_finds_the_known_delay()
    {
        var random = new Random(12);
        var template = new float[256];
        for (var i = 0; i < template.Length; i++) template[i] = (float)(random.NextDouble() * 2 - 1);
        var recording = new float[8192];
        const int delay = 1234;
        Array.Copy(template, 0, recording, delay, template.Length);
        var correlation = Fft.CrossCorrelate(recording, template, 16_384);
        var peak = 0; var best = 0.0;
        for (var i = 0; i < correlation.Length; i++)
            if (Math.Abs(correlation[i]) > best) { best = Math.Abs(correlation[i]); peak = i; }
        peak.Should().Be(delay);
    }

    [Fact]
    public async Task Two_burst_session_recovers_a_thirty_ms_difference()
    {
        var options = new CalibrationOptions(Runs: 5, RequiredValidRuns: 3, RecordMs: 2500, PreRollMs: 250, GapMs: 0);
        var session = new CalibrationSession(Rate, options, haasMs: 14);
        var random = new Random(13);
        var run = 0;

        var result = await session.RunAsync((laptop, bluetooth, _) =>
        {
            var jitter = (run++ % 5 - 2) * .4;
            var recording = new float[Rate * 2500 / 1000];
            AddBurst(recording, laptop.Samples, 250 + 120 + jitter);
            AddBurst(recording, bluetooth.Samples, 250 + 150 + jitter);
            for (var i = 0; i < recording.Length; i++) recording[i] += (float)((random.NextDouble() * 2 - 1) * .0005);
            return Task.FromResult(new CalibrationCapture(recording, Rate, 250));
        });

        result.DeltaMs.Should().BeApproximately(30, 1.5);
        result.ValidRuns.Should().Be(5);
        result.RecommendedLaptopDelayMs.Should().BeApproximately(30, 1.5);
        result.RecommendedBluetoothDelayMs.Should().BeApproximately(14, .1);
    }

    [Fact]
    public async Task Calibration_fails_when_no_burst_can_be_found()
    {
        var session = new CalibrationSession(Rate, new CalibrationOptions(Runs: 5, RequiredValidRuns: 3, GapMs: 0));
        var exception = await Assert.ThrowsAsync<CalibrationFailedException>(() =>
            session.RunAsync((_, _, _) => Task.FromResult(new CalibrationCapture(new float[Rate], Rate, 0))));
        exception.Message.Should().Contain("Calibration failed");
        exception.Runs.Should().HaveCount(5);
        exception.Runs.Should().OnlyContain(x => !x.Valid);
    }

    [Fact]
    public void Accumulator_uses_the_median_and_requires_three_valid_runs()
    {
        var accumulator = new CalibrationAccumulator { RequiredValidRuns = 3, MaxRuns = 5 };
        accumulator.Add(new BurstArrival(100, 130, 20, 20, 1, 1, true));
        accumulator.Add(new BurstArrival(102, 131, 20, 20, 1, 1, true));
        accumulator.Add(new BurstArrival(101, 132, 20, 20, 1, 1, true));
        accumulator.Add(new BurstArrival(0, 0, 1, 1, 0, 0, false));
        accumulator.Add(new BurstArrival(500, 530, 20, 20, 1, 1, true));

        accumulator.TryGetResult(out var laptop, out var bluetooth, out var delta, out var valid).Should().BeTrue();
        laptop.Should().Be(101.5);
        bluetooth.Should().Be(131.5);
        delta.Should().Be(30);
        valid.Should().Be(4);
    }

    [Fact]
    public void Aligner_clamps_the_laptop_delay_and_applies_both_trims()
    {
        var (laptop, bluetooth) = LatencyAligner.Compute(50, 220, 14, laptopTrimMs: 3, bluetoothTrimMs: -2);
        laptop.Should().BeApproximately(173, 1e-9);
        bluetooth.Should().BeApproximately(12, 1e-9);

        LatencyAligner.Compute(200, 100, 14).LaptopDelayMs.Should().Be(0);
        LatencyAligner.Compute(200, 100, 14).BluetoothDelayMs.Should().Be(114);
        LatencyAligner.Compute(0, 900, 14, maxDelayMs: 500).LaptopDelayMs.Should().Be(500);
        LatencyAligner.FromDelta(40, 10).LaptopDelayMs.Should().Be(40);
    }

    [Fact]
    public void Av_lag_estimator_uses_the_slowest_path_and_the_measured_total_when_present()
    {
        var laptop = new AvLagEstimator.OutputLatency(50, 3, 50, .7, 50, 10, 0);
        var bluetooth = new AvLagEstimator.OutputLatency(50, 3, 50, .7, 50, 10, 170);
        laptop.TotalMs.Should().BeApproximately(163.7, 1e-9);
        AvLagEstimator.Estimate([laptop, bluetooth]).Should().BeApproximately(333.7, 1e-9);
        AvLagEstimator.Estimate([laptop, bluetooth], measuredTotalMs: 240).Should().Be(240);
        AvLagEstimator.Describe(240).Should().Contain("Audio is about 240 ms behind video")
            .And.Contain("EARLIER").And.Contain("VLC").And.Contain("Browser streaming cannot be adjusted");
    }

    [Fact]
    public void Calibration_settings_store_both_measured_latencies_and_the_av_total()
    {
        var settings = new AppSettings();
        var result = new CalibrationResult(100, 130, 30, 5, 5, 30, 14, []);
        CalibrationSettings.Apply(settings, result);
        settings.Outputs[0].MeasuredLatencyMs.Should().Be(100);
        settings.Outputs[1].MeasuredLatencyMs.Should().Be(130);
        settings.MeasuredAvLagMs.Should().Be(130);
    }

    [Fact]
    public void Engine_injects_both_bursts_at_the_same_index_without_limiter_delay()
    {
        var engine = new AudioEngine(Rate, 1024);
        var laptop = new float[480];
        var bluetooth = new float[480];
        Array.Fill(laptop, .1f);
        Array.Fill(bluetooth, -.2f);
        engine.BeginCalibration(laptop, bluetooth);
        engine.IsCalibrating.Should().BeTrue();
        engine.Process(new float[960]);

        engine.Outputs[0][0].Should().Be(.1f);
        engine.Outputs[0][1].Should().Be(.1f);
        engine.Outputs[1][0].Should().Be(-.2f);
        engine.CalibrationStartedMs.Should().BeGreaterThan(0);
        engine.Outputs[0][958].Should().Be(.1f);
        engine.Outputs[0][960].Should().Be(0);

        engine.EndCalibration();
        engine.IsCalibrating.Should().BeFalse();
        engine.Process(new float[960]);
        engine.Outputs[0][0].Should().Be(0);
    }

    private static void AddBurst(float[] recording, float[] burst, double offsetMs)
    {
        var offset = (int)Math.Round(offsetMs * Rate / 1000);
        for (var i = 0; i < burst.Length && offset + i < recording.Length; i++)
            recording[offset + i] += burst[i];
    }
}
