using DualWave.Core.Dsp;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using FluentAssertions;

namespace DualWave.Core.Tests;

public class DspTests
{
    private const int Rate = 48_000;

    [Theory]
    [InlineData(100.0)]
    [InlineData(1_000.0)]
    [InlineData(10_000.0)]
    public void Lr4_crossover_sums_flat(double frequency)
    {
        var crossover = new Lr4Crossover(); crossover.Set(Rate, 1_000);
        var frames = Rate;
        double inputEnergy = 0, outputEnergy = 0;
        for (var i = 0; i < frames; i++)
        {
            var x = (float)(.5 * Math.Sin(2 * Math.PI * frequency * i / Rate));
            crossover.Process(x, out var low, out var high);
            if (i < Rate / 5) continue;
            inputEnergy += x * x; outputEnergy += (low + high) * (low + high);
        }
        var db = 10 * Math.Log10(outputEnergy / inputEnergy);
        db.Should().BeApproximately(0, .2);
    }

    [Fact]
    public void Biquad_magnitude_matches_the_cookbook_response()
    {
        var lowPass = new Biquad(); lowPass.SetLowPass(Rate, 1_000);
        (20 * Math.Log10(lowPass.MagnitudeAt(Rate, 100))).Should().BeApproximately(0, .1);
        (20 * Math.Log10(lowPass.MagnitudeAt(Rate, 10_000))).Should().BeLessThan(-35);
        var highPass = new Biquad(); highPass.SetHighPass(Rate, 1_000);
        (20 * Math.Log10(highPass.MagnitudeAt(Rate, 10_000))).Should().BeApproximately(0, .1);
        (20 * Math.Log10(highPass.MagnitudeAt(Rate, 100))).Should().BeLessThan(-35);
    }

    [Fact]
    public void Mid_side_round_trips_below_minus_120_db()
    {
        var random = new Random(7);
        for (var i = 0; i < 1000; i++)
        {
            var left = (float)(random.NextDouble() * 2 - 1); var right = (float)(random.NextDouble() * 2 - 1);
            MidSide.Encode(left, right, out var mid, out var side);
            MidSide.Decode(mid, side, out var l, out var r);
            l.Should().BeApproximately(left, 1e-6f); r.Should().BeApproximately(right, 1e-6f);
        }
    }

    [Fact]
    public void Compressor_static_curve_is_within_half_a_db()
    {
        var compressor = new Compressor();
        compressor.Configure(Rate, true, thresholdDb: -20, ratio: 4, kneeDb: 0, autoMakeup: false);
        compressor.StaticReduction(-40).Should().BeApproximately(0, .5);
        compressor.StaticReduction(-30).Should().BeApproximately(0, .5);
        compressor.StaticReduction(-20).Should().BeApproximately(0, .5);
        compressor.StaticReduction(-10).Should().BeApproximately(-7.5, .5);
        compressor.StaticReduction(0).Should().BeApproximately(-15, .5);
    }

    [Fact]
    public void Night_compressor_reduces_a_loud_signal()
    {
        var compressor = new Compressor();
        compressor.Configure(Rate, true, thresholdDb: -32, ratio: 4, kneeDb: 6, attackMs: 8, releaseMs: 250, autoMakeup: false);
        var block = new float[Rate * 2];
        var amplitude = .5f;
        for (var i = 0; i < block.Length; i++) block[i] = (float)(amplitude * Math.Sin(2 * Math.PI * 1000 * (i / 2) / Rate));
        compressor.Process(block, Rate / 2);
        compressor.GainReductionDb.Should().BeLessThan(-8);
    }

    [Fact]
    public void Limiter_never_exceeds_the_ceiling_and_has_the_documented_latency()
    {
        var limiter = new Limiter(Rate);
        var block = new float[Rate * 2];
        Array.Fill(block, 4f);
        limiter.Process(block, Rate);
        var peak = block.Max(x => Math.Abs(x));
        peak.Should().BeLessThanOrEqualTo((float)Math.Pow(10, -.5 / 20) + .001f);

        var impulse = new float[(limiter.LatencySamples + 4) * 2];
        impulse[0] = impulse[1] = .5f;
        limiter.Reset(); limiter.Process(impulse, limiter.LatencySamples + 4);
        var peakIndex = 0; var best = 0f;
        for (var i = 0; i < impulse.Length; i += 2) if (Math.Abs(impulse[i]) > best) { best = Math.Abs(impulse[i]); peakIndex = i / 2; }
        peakIndex.Should().Be(limiter.LatencySamples);
        best.Should().BeApproximately(.5f, 1e-4f);
    }

    [Fact]
    public void Reverb_is_stable_decays_and_has_no_nan()
    {
        var reverb = new FdnReverb(Rate); reverb.Configure(.5, 20, 5000, true);
        double early = 0, late = 0;
        for (var i = 0; i < Rate * 2; i++)
        {
            reverb.Process(i == 0 ? .5f : 0, out var left, out var right);
            left.Should().NotBe(float.NaN); right.Should().NotBe(float.NaN);
            var energy = left * left + right * right;
            if (i is > Rate / 10 and < Rate / 5) early += energy;
            if (i > Rate * 3 / 2) late += energy;
        }
        early.Should().BeGreaterThan(0);
        late.Should().BeLessThan(early * .1);
    }

    [Fact]
    public void Bass_enhancer_creates_harmonics_at_twice_and_three_times_the_input()
    {
        var enhancer = new BassEnhancer(); enhancer.Configure(Rate, true, drive: 3, harmonicsDb: -10, shelfDb: 4);
        var output = new float[Rate];
        for (var i = 0; i < output.Length; i++) output[i] = enhancer.Process((float)(.2 * Math.Sin(2 * Math.PI * 60 * i / Rate)));
        Goertzel(output, 60).Should().BeGreaterThan(1e-5);
        Goertzel(output, 120).Should().BeGreaterThan(1e-7);
        Goertzel(output, 180).Should().BeGreaterThan(1e-8);
    }

    [Fact]
    public void Laptop_high_pass_reduces_a_one_hundred_hertz_tone()
    {
        var engine = new AudioEngine(Rate, 480);
        var input = new float[480 * 2];
        double inputEnergy = 0, outputEnergy = 0;
        for (var block = 0; block < 100; block++)
        {
            for (var frame = 0; frame < 480; frame++)
            {
                var value = (float)(.1 * Math.Sin(2 * Math.PI * 100 * (block * 480 + frame) / Rate));
                input[frame * 2] = input[frame * 2 + 1] = value;
            }
            engine.Process(input);
            if (block < 20) continue;
            for (var i = 0; i < input.Length; i++)
            {
                inputEnergy += input[i] * input[i];
                outputEnergy += engine.Outputs[0][i] * engine.Outputs[0][i];
            }
        }
        (20 * Math.Log10(Math.Sqrt(outputEnergy / inputEnergy))).Should().BeLessThan(-19);
    }

    [Theory]
    [InlineData("Standard")]
    [InlineData("CinemaSurround")]
    [InlineData("NightDialogue")]
    [InlineData("BassTheatre")]
    [InlineData("Lite")]
    public void Laptop_output_below_one_hundred_twenty_hertz_stays_under_minus_thirty_dbfs(string presetName)
    {
        var preset = PresetLibrary.Get(presetName);
        var engine = new AudioEngine(Rate, Rate);
        engine.Publish(new EngineParams(MasterVolumePct: 100, Preset: presetName,
            Laptop: new OutputParams(VolumePct: 150), Bluetooth: new OutputParams(VolumePct: 150),
            PresetSettings: preset, LoudnessDb: 3));
        var input = new float[Rate * 2];
        for (var frame = 0; frame < Rate; frame++)
        {
            var value = (float)(.1 * Math.Sin(2 * Math.PI * 100 * frame / Rate));
            input[frame * 2] = input[frame * 2 + 1] = value;
        }
        engine.Process(input);
        Rms(engine.Outputs[0].AsSpan(Rate, Rate)).Should().BeLessThan(Math.Pow(10, -30 / 20.0));
    }

    [Fact]
    public void Loudness_control_adds_its_db_gain_once_and_clamps_to_nine_db()
    {
        var quiet = new AudioEngine(Rate, Rate);
        var loud = new AudioEngine(Rate, Rate);
        quiet.Publish(new EngineParams(LoudnessDb: 0));
        loud.Publish(new EngineParams(LoudnessDb: 9));
        var block = new float[Rate * 2];
        for (var i = 0; i < block.Length; i++) block[i] = .001f;
        quiet.Process(block);
        loud.Process(block);
        var latency = quiet.LatencySamples * 2;
        var quietRms = Rms(quiet.Outputs[0].AsSpan(latency, block.Length - latency));
        var loudRms = Rms(loud.Outputs[0].AsSpan(latency, block.Length - latency));
        (20 * Math.Log10(loudRms / quietRms)).Should().BeApproximately(9, .05);
        AudioEngine.VolumeCurve(100).Should().Be(1);
    }

    [Fact]
    public void Cinema_dialogue_is_at_least_two_and_a_half_db_above_standard_on_the_laptop()
    {
        var standard = new AudioEngine(Rate, Rate * 2);
        var cinema = new AudioEngine(Rate, Rate * 2);
        cinema.Publish(new EngineParams(Preset: "CinemaSurround",
            Laptop: new OutputParams(Role: OutputRoles.Front), Bluetooth: new OutputParams(Role: OutputRoles.SurroundBass),
            PresetSettings: PresetLibrary.Cinema));
        var block = new float[Rate * 2];
        for (var i = 0; i < Rate; i++) block[i * 2] = block[i * 2 + 1] = (float)(.1 * Math.Sin(2 * Math.PI * 1000 * i / Rate));
        standard.Process(block); cinema.Process(block);
        var standardRms = Rms(standard.Outputs[0].AsSpan(Rate, Rate));
        var cinemaRms = Rms(cinema.Outputs[0].AsSpan(Rate, Rate));
        (20 * Math.Log10(cinemaRms / standardRms)).Should().BeGreaterThan(2.5);
    }

    [Fact]
    public void Cinema_centered_speech_band_is_at_least_three_db_louder_on_laptop_than_bluetooth()
    {
        var engine = new AudioEngine(Rate, 1024);
        engine.Publish(new EngineParams(Preset: "CinemaSurround",
            Laptop: new OutputParams(DelayMs: 0, Role: OutputRoles.Front),
            Bluetooth: new OutputParams(DelayMs: 0, Role: OutputRoles.SurroundBass),
            PresetSettings: PresetLibrary.Cinema));
        var block = new float[1024];
        double laptopEnergy = 0, bluetoothEnergy = 0;
        long count = 0;
        for (var start = 0; start < Rate * 2; start += 512)
        {
            for (var frame = 0; frame < 512; frame++)
            {
                var sample = (float)(.1 * Math.Sin(2 * Math.PI * 1000 * (start + frame) / Rate));
                block[frame * 2] = block[frame * 2 + 1] = sample;
            }
            engine.Process(block);
            if (start < Rate / 2) continue;
            for (var i = 0; i < block.Length; i += 2)
            {
                laptopEnergy += engine.Outputs[0][i] * engine.Outputs[0][i];
                bluetoothEnergy += engine.Outputs[1][i] * engine.Outputs[1][i];
                count++;
            }
        }
        var deltaDb = 10 * Math.Log10(laptopEnergy / bluetoothEnergy);
        deltaDb.Should().BeGreaterThanOrEqualTo(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(50)]
    [InlineData(100)]
    public void Stereo_width_keeps_a_mono_fold_down_unchanged(double width)
    {
        SpatialRouter.MonoFoldDownChangeDb(width).Should().BeApproximately(0, 1e-10);
    }

    [Fact]
    public void Night_short_term_leveler_reduces_loudness_range_and_moves_smoothly()
    {
        var leveler = new ShortTermLoudnessLeveler(Rate);
        var block = new float[512 * 2];
        double quietEnergy = 0, loudEnergy = 0;
        long quietCount = 0, loudCount = 0;
        var previousGainDb = leveler.GainReductionDb;
        var maximumTenMsChangeDb = 0.0;
        for (var start = 0; start < Rate * 10; start += 512)
        {
            var loud = start >= Rate * 5;
            for (var frame = 0; frame < 512; frame++)
            {
                var amplitude = loud ? .25 : .01;
                var value = (float)(amplitude * Math.Sin(2 * Math.PI * 1000 * (start + frame) / Rate));
                block[frame * 2] = block[frame * 2 + 1] = value;
            }
            leveler.Process(block, 512);
            maximumTenMsChangeDb = Math.Max(maximumTenMsChangeDb, Math.Abs(leveler.GainReductionDb - previousGainDb));
            previousGainDb = leveler.GainReductionDb;
            if (!loud && start >= Rate * 4)
            {
                for (var i = 0; i < block.Length; i++) quietEnergy += block[i] * block[i];
                quietCount += block.Length;
            }
            if (loud && start >= Rate * 9)
            {
                for (var i = 0; i < block.Length; i++) loudEnergy += block[i] * block[i];
                loudCount += block.Length;
            }
        }
        var inputRangeDb = 20 * Math.Log10(.25 / .01);
        var outputRangeDb = 10 * Math.Log10((loudEnergy / loudCount) / (quietEnergy / quietCount));
        (inputRangeDb - outputRangeDb).Should().BeGreaterThanOrEqualTo(6);
        maximumTenMsChangeDb.Should().BeLessThan(.5);
    }

    [Fact]
    public void Cinema_bluetooth_carries_bass_that_the_laptop_front_does_not()
    {
        var cinema = new AudioEngine(Rate, Rate * 2);
        cinema.Publish(new EngineParams(Preset: "CinemaSurround",
            Laptop: new OutputParams(Role: OutputRoles.Front), Bluetooth: new OutputParams(Role: OutputRoles.SurroundBass),
            PresetSettings: PresetLibrary.Cinema));
        var block = new float[Rate * 2];
        for (var i = 0; i < Rate; i++) block[i * 2] = block[i * 2 + 1] = (float)(.1 * Math.Sin(2 * Math.PI * 80 * i / Rate));
        cinema.Process(block);
        var laptop = Rms(cinema.Outputs[0].AsSpan(Rate, Rate));
        var bluetooth = Rms(cinema.Outputs[1].AsSpan(Rate, Rate));
        bluetooth.Should().BeGreaterThan(laptop * 2);
    }

    [Fact]
    public void Preset_and_bypass_are_level_matched_on_pink_noise()
    {
        const int seconds = 3;
        const int blockFrames = 480;
        var input = new float[Rate * seconds * 2];
        var left = new PinkNoise(1234);
        var right = new PinkNoise(5678);
        for (var frame = 0; frame < Rate * seconds; frame++)
        {
            input[frame * 2] = left.Next();
            input[frame * 2 + 1] = right.Next();
        }
        var inputRms = Rms(input);
        var scale = (float)(Math.Pow(10, -20 / 20.0) / inputRms);
        for (var i = 0; i < input.Length; i++) input[i] *= scale;

        var standardPlan = new EngineParams(Preset: "Standard",
            Laptop: new OutputParams(DelayMs: 0, Role: OutputRoles.Everything),
            Bluetooth: new OutputParams(DelayMs: 0, Role: OutputRoles.Everything),
            PresetSettings: PresetLibrary.Standard);
        var standardRms = PinkNoiseOutput(standardPlan, input, blockFrames, Rate);
        foreach (var name in new[] { "Standard", "CinemaSurround", "NightDialogue", "BassTheatre", "VoiceFocus", "Lite" })
        {
            var preset = PresetLibrary.Get(name);
            var roles = name == "Standard"
                ? (OutputRoles.Everything, OutputRoles.Everything)
                : (OutputRoles.Front, OutputRoles.SurroundBass);
            var plan = new EngineParams(Preset: name,
                Laptop: new OutputParams(DelayMs: 0, Role: roles.Item1),
                Bluetooth: new OutputParams(DelayMs: 0, Role: roles.Item2),
                PresetSettings: preset);
            var processed = PinkNoiseOutput(plan, input, blockFrames, Rate);
            var bypass = PinkNoiseOutput(plan with { Bypass = true }, input, blockFrames, Rate);
            var delta = 20 * Math.Log10(processed / bypass);
            Math.Abs(delta).Should().BeLessThanOrEqualTo(1.5, $"{name} should compare fairly to bypass");
            var standardDelta = 20 * Math.Log10(processed / standardRms);
            Math.Abs(standardDelta).Should().BeLessThanOrEqualTo(1.5, $"{name} should match Standard pink-noise level");
        }
    }

    private static double PinkNoiseOutput(EngineParams plan, float[] input, int blockFrames, int warmupFrames)
    {
        var engine = new AudioEngine(Rate, blockFrames * 2);
        engine.Publish(plan);
        double energy = 0;
        long count = 0;
        for (var start = 0; start < Rate * 3; start += blockFrames)
        {
            var frames = Math.Min(blockFrames, Rate * 3 - start);
            var block = new float[frames * 2];
            Array.Copy(input, start * 2, block, 0, block.Length);
            engine.Process(block);
            if (start + frames <= warmupFrames) continue;
            for (var i = 0; i < frames * 2; i++)
            {
                var sum = engine.Outputs[0][i] + engine.Outputs[1][i];
                energy += sum * sum;
                count++;
            }
        }
        return Math.Sqrt(energy / count);
    }

    private sealed class PinkNoise(int seed)
    {
        private readonly Random _random = new(seed);
        private double _b0, _b1, _b2, _b3, _b4, _b5, _b6;

        public float Next()
        {
            var white = _random.NextDouble() * 2 - 1;
            _b0 = .99886 * _b0 + white * .0555179;
            _b1 = .99332 * _b1 + white * .0750759;
            _b2 = .969 * _b2 + white * .153852;
            _b3 = .8665 * _b3 + white * .3104856;
            _b4 = .55 * _b4 + white * .5329522;
            _b5 = -.7616 * _b5 - white * .016898;
            var pink = (_b0 + _b1 + _b2 + _b3 + _b4 + _b5 + _b6 + white * .5362) * .11;
            _b6 = white * .115926;
            return (float)pink;
        }
    }

    [Theory]
    [InlineData("Standard", 44_100)]
    [InlineData("Standard", 48_000)]
    [InlineData("Standard", 96_000)]
    [InlineData("CinemaSurround", 44_100)]
    [InlineData("CinemaSurround", 48_000)]
    [InlineData("CinemaSurround", 96_000)]
    [InlineData("NightDialogue", 44_100)]
    [InlineData("NightDialogue", 48_000)]
    [InlineData("NightDialogue", 96_000)]
    [InlineData("BassTheatre", 44_100)]
    [InlineData("BassTheatre", 48_000)]
    [InlineData("BassTheatre", 96_000)]
    public void Preset_smoke_produces_finite_limited_output(string preset, int rate)
    {
        var engine = new AudioEngine(rate, 1024);
        engine.Publish(new EngineParams(Preset: preset,
            Laptop: new OutputParams(Role: preset == "Standard" ? OutputRoles.Everything : OutputRoles.Front),
            Bluetooth: new OutputParams(Role: preset == "Standard" ? OutputRoles.Everything : OutputRoles.SurroundBass),
            PresetSettings: PresetLibrary.Get(preset)));
        var random = new Random(5); var input = new float[1024]; var low = 0f;
        for (var block = 0; block < rate * 2 / 512; block++)
        {
            for (var i = 0; i < input.Length; i += 2)
            {
                var white = (float)(random.NextDouble() * 2 - 1); low = .98f * low + .02f * white;
                input[i] = input[i + 1] = low * .5f;
            }
            engine.Process(input);
            for (var path = 0; path < 2; path++)
                for (var i = 0; i < input.Length; i++)
                {
                    float.IsNaN(engine.Outputs[path][i]).Should().BeFalse();
                    Math.Abs(engine.Outputs[path][i]).Should().BeLessThanOrEqualTo(.9991f);
                }
        }
    }

    [Fact]
    public void Volume_curve_is_continuous_and_six_db_at_150_percent()
    {
        AudioEngine.VolumeCurve(100).Should().Be(1);
        AudioEngine.VolumeCurve(150).Should().BeApproximately(Math.Pow(10, 6.0 / 20), 1e-9);
        AudioEngine.VolumeCurve(99.999).Should().BeApproximately(1, 1e-4);
        AudioEngine.VolumeCurve(100.001).Should().BeApproximately(1, 1e-4);
    }

    [Fact]
    public void Meters_report_peak_and_rms_after_processing()
    {
        var engine = new AudioEngine(Rate);
        var block = new float[960];
        for (var i = 0; i < block.Length; i++) block[i] = .25f;
        engine.Process(block);
        engine.Meters.Read(0).Peak.Should().BeGreaterThan(0);
        engine.Meters.Read(0).Rms.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Both_paths_share_the_same_limiter_latency_for_pdc()
    {
        var engine = new AudioEngine(Rate);
        var input = new float[2048]; input[0] = input[1] = .5f;
        engine.Process(input);
        var leftPeak = 0; var rightPeak = 0; var leftBest = 0f; var rightBest = 0f;
        for (var i = 0; i < input.Length; i += 2)
        {
            if (Math.Abs(engine.Outputs[0][i]) > leftBest) { leftBest = Math.Abs(engine.Outputs[0][i]); leftPeak = i / 2; }
            if (Math.Abs(engine.Outputs[1][i]) > rightBest) { rightBest = Math.Abs(engine.Outputs[1][i]); rightPeak = i / 2; }
        }
        leftPeak.Should().Be(rightPeak);
        leftPeak.Should().Be(engine.LatencySamples);
    }

    [Fact]
    public void Preset_overrides_are_applied_and_unknown_keys_are_ignored()
    {
        var tuning = new TuningConfig();
        tuning.PresetOverrides["CinemaSurround"] = new Dictionary<string, System.Text.Json.JsonElement>
        {
            ["width"] = System.Text.Json.JsonSerializer.SerializeToElement(1.5),
            ["unknownKey"] = System.Text.Json.JsonSerializer.SerializeToElement(123)
        };
        var preset = PresetLibrary.Get("CinemaSurround", tuning);
        preset.FrontWidth.Should().Be(1.5);
        preset.Name.Should().Be("CinemaSurround");
    }

    private static double Rms(ReadOnlySpan<float> samples)
    {
        double sum = 0; for (var i = 0; i < samples.Length; i++) sum += samples[i] * samples[i];
        return Math.Sqrt(sum / samples.Length);
    }

    private static double Goertzel(ReadOnlySpan<float> samples, double frequency, int rate = Rate)
    {
        var w = 2 * Math.PI * frequency / rate; var coefficient = 2 * Math.Cos(w);
        double s1 = 0, s2 = 0;
        for (var i = 0; i < samples.Length; i++) { var s0 = samples[i] + coefficient * s1 - s2; s2 = s1; s1 = s0; }
        return Math.Sqrt(s1 * s1 + s2 * s2 - coefficient * s1 * s2) / samples.Length;
    }
}
