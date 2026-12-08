using DualWave.Core.Abstractions;
using DualWave.Core.Buffers;
using DualWave.Core.Resampling;
using DualWave.Core.Sync;
using DualWave.Core.Settings;
using DualWave.Core.Engine;
using FluentAssertions;

namespace DualWave.Core.Tests;

public class CoreTests
{
    [Fact]
    public void Ring_preserves_order_and_drops_oldest()
    {
        var ring = new SpscRing(4); ring.Write([1, 2, 3, 4]); ring.Write([5, 6], true);
        var result = new float[4]; ring.Read(result).Should().Be(4); result.Should().Equal(3, 4, 5, 6);
    }
    [Fact]
    public void Ring_overwrite_with_a_buffer_larger_than_capacity_keeps_the_newest_frames()
    {
        var ring = new SpscRing(4); ring.Write([1, 2, 3, 4, 5, 6], true); var result = new float[4]; ring.Read(result).Should().Be(4); result.Should().Equal(3, 4, 5, 6);
    }
    [Fact]
    public async Task Ring_has_one_producer_and_consumer_order_for_ten_million_values()
    {
        const int count = 10_000_000; var ring = new SpscRing(4096); var producer = Task.Run(() => { var value = new float[1]; for (var i = 0; i < count; i++) { value[0] = i; while (ring.Write(value) == 0) Thread.Yield(); } });
        var buffer = new float[257]; var expected = 0;
        while (expected < count) { var got = ring.Read(buffer); if (got == 0) { Thread.Yield(); continue; } for (var i = 0; i < got; i++) buffer[i].Should().Be(expected++); }
        await producer;
    }
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(480)]
    [InlineData(24000)]
    public void Delay_line_places_impulse(int delay)
    {
        var line = new DelayLine(48000, .6, delay / 48.0); var input = new float[(delay + 2) * 2]; input[0] = input[1] = 1;
        var output = new float[input.Length]; line.Process(input, output);
        output[delay * 2].Should().BeApproximately(1, .0001f);
    }
    [Fact]
    public void Fractional_delay_splits_an_impulse_between_samples()
    {
        var line = new DelayLine(48000, .6, 2.5 / 48.0); var input = new float[20]; input[0] = 1;
        var output = new float[20]; line.Process(input, output); (output[4] + output[6]).Should().BeApproximately(1, .001f);
    }
    [Fact]
    public void Drift_controller_corrects_positive_fill_error()
    {
        var drift = new DriftController(40); var value = drift.Update(45); value.Should().BeGreaterThan(0);
    }
    [Fact]
    public void Standard_engine_preserves_laptop_stereo_and_sends_a_mono_mix_to_bluetooth()
    {
        const int rate = 48000;
        var engine = new AudioEngine(rate, rate); var input = new float[rate * 2];
        for (var frame = 0; frame < rate; frame++) input[frame * 2] = (float)(.25 * Math.Sin(2 * Math.PI * 1000 * frame / rate));
        engine.Process(input);
        double laptopLeft = 0, laptopRight = 0;
        for (var i = rate * 2 / 4; i < input.Length; i += 2)
        {
            laptopLeft += engine.Outputs[0][i] * engine.Outputs[0][i];
            laptopRight += engine.Outputs[0][i + 1] * engine.Outputs[0][i + 1];
            engine.Outputs[1][i].Should().BeApproximately(engine.Outputs[1][i + 1], 1e-6f);
        }
        laptopLeft.Should().BeGreaterThan(laptopRight * 1000);
    }
    [Fact]
    public void Missing_speakers_get_effective_remapped_roles()
    {
        RoleRemapper.Remap(["Front", "SurroundBass"], [true, true]).Should().Equal("Front", "SurroundBass");
        RoleRemapper.Remap(["Front", "SurroundBass"], [true, false]).Should().Equal("Everything", "SurroundBass");
        RoleRemapper.Remap(["Front", "SurroundBass"], [false, true]).Should().Equal("Front", "Everything");
    }
    [Fact]
    public void Engine_process_has_no_managed_allocations_after_warmup()
    {
        var engine = new AudioEngine(48000); var input = new float[1024]; engine.Process(input);
        var before = GC.GetAllocatedBytesForCurrentThread(); for (var i = 0; i < 100; i++) engine.Process(input); var after = GC.GetAllocatedBytesForCurrentThread();
        (after - before).Should().Be(0);
    }
    [Fact]
    public void Fake_endpoints_route_independently_when_one_disconnects()
    {
        var capture = new FakeCaptureSource(); var endpoints = new[] { new FakeRenderEndpoint("laptop"), new FakeRenderEndpoint("bluetooth") };
        var engine = new AudioEngine(capture.Format.SampleRate); var input = new float[960];
        for (var block = 0; block < 100; block++)
        {
            capture.TryRead(input, out var frames, out _); engine.Process(input.AsSpan(0, frames * 2));
            if (block == 30) endpoints[1].Connected = false;
            if (block == 70) endpoints[1].Connected = true;
            for (var i = 0; i < endpoints.Length; i++) endpoints[i].TryWrite(engine.Outputs[i], frames, out _);
        }
        endpoints[0].FramesWritten.Should().Be(48000);
        endpoints[1].FramesWritten.Should().Be(28800);
    }
    [Fact]
    public void Output_state_machine_reconnects_with_backoff()
    {
        var state = new OutputStateMachine(); var now = DateTimeOffset.UtcNow; state.BeginOpen(); state.Fault(now); state.State.Should().Be(DualWave.Core.Abstractions.EndpointState.Reconnecting); state.ShouldRetry(now.AddSeconds(1), true).Should().BeTrue();
    }
    [Fact]
    public void Resampler_pull_does_not_allocate()
    {
        var r = new VariableRateResampler(48000, 48000); var input = new float[2048]; var output = new float[2048];
        r.Process(input, output); var before = GC.GetAllocatedBytesForCurrentThread(); r.Process(input, output, .0001); var after = GC.GetAllocatedBytesForCurrentThread();
        (after - before).Should().Be(0);
    }
    [Fact]
    public void Resampler_preserves_one_kilohertz_pitch_when_converting_441_to_48()
    {
        var resampler = new VariableRateResampler(44100, 48000); var input = new float[882]; var output = new float[1024]; var samples = new List<float>();
        for (var block = 0; block < 10; block++)
        {
            for (var i = 0; i < 441; i++) { var sample = MathF.Sin(2 * MathF.PI * 1000 * (block * 441 + i) / 44100); input[2 * i] = input[2 * i + 1] = sample; }
            var frames = resampler.Process(input, output); for (var i = 0; i < frames * 2; i += 2) samples.Add(output[i]);
        }
        var crossings = 0; for (var i = 1; i < samples.Count; i++) if (samples[i - 1] <= 0 && samples[i] > 0) crossings++;
        (crossings / .1).Should().BeApproximately(1000, 20);
    }
    [Fact]
    public void Drift_controller_converges_under_three_hundred_ppm_offset()
    {
        var drift = new DriftController(40); var fill = 40.0;
        for (var i = 0; i < 1800; i++) { fill += (300 / 1_000_000.0 - drift.Adjustment) * 20; drift.Update(fill); }
        Math.Abs(fill - 40).Should().BeLessThan(3);
    }
    [Fact]
    public void Settings_round_trip_and_corrupt_recovery()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "settings.json"); var store = new SettingsStore(path);
        try { store.Save(new AppSettings { Preset = "Standard" }); store.Load().Preset.Should().Be("Standard"); File.WriteAllText(path, "{"); store.Load().Preset.Should().Be("Balanced"); File.Exists(path + ".bad").Should().BeTrue(); }
        finally { foreach (var p in Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + "*")) File.Delete(p); }
    }
    [Fact]
    public void Loudness_defaults_to_unity_and_is_clamped_on_load()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "settings.json"); var store = new SettingsStore(path);
        try
        {
            File.WriteAllText(path, "{}");
            store.Load().LoudnessDb.Should().Be(0);
            store.Save(new AppSettings { LoudnessDb = 3 });
            store.Load().LoudnessDb.Should().Be(3);
            File.WriteAllText(path, "{\"loudnessDb\":12}");
            store.Load().LoudnessDb.Should().Be(9);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
    [Fact]
    public void Version_zero_settings_are_migrated()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "settings.json"); var store = new SettingsStore(path);
        try { File.WriteAllText(path, "{\"version\":0,\"volume\":65,\"frontDelayMs\":123,\"bt1EndpointId\":\"bt-a\"}"); var settings = store.Load(); settings.Version.Should().Be(2); settings.MasterVolumePct.Should().Be(65); settings.Outputs[0].DelayMs.Should().Be(123); settings.Outputs[1].EndpointId.Should().Be("bt-a"); }
        finally { if (File.Exists(path)) File.Delete(path); }
    }
    [Fact]
    public void Tuning_configuration_reads_drift_and_latency_profile_values()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try { File.WriteAllText(path, "{\"version\":1,\"drift\":{\"kpPerMs\":0.0003},\"latencyProfiles\":{\"Balanced\":{\"bufferMs\":60,\"fifoTargetMs\":42}}}"); var config = TuningConfig.Load(path); config.Drift.KpPerMs.Should().Be(.0003); config.LatencyProfiles["Balanced"].FifoTargetMs.Should().Be(42); }
        finally { File.Delete(path); }
    }

    private static EndpointDescriptor Endpoint(string id, string name, string? formFactor, int rate = 48_000, int channels = 2, string instanceId = "", string enumerator = "", bool isDefault = false) =>
        new(id, name, instanceId, enumerator, rate, channels, isDefault, formFactor);

    [Theory]
    [InlineData("Speakers", 44_100, "Speakers (Realtek Audio)", true)]
    [InlineData("Speakers", 48_000, "Speakers (Realtek Audio)", true)]
    [InlineData("Speakers", 96_000, "Speakers (Realtek Audio)", true)]
    [InlineData("Speakers", 192_000, "Speakers (Realtek Audio)", true)]
    [InlineData("Headphones", 48_000, "Speakers (Realtek Audio)", true)]
    [InlineData("Headset", 48_000, "Speakers (Realtek Audio)", true)]
    // Form factor present → laptop speaker.
    [InlineData(null, 48_000, "Speakers (Realtek Audio)", true)]
    // Name-based fallback: no form factor, name contains "Speakers" → laptop speaker.
    [InlineData(null, 48_000, "Digital Output (Realtek Audio)", false)]
    public void Form_factor_drives_laptop_speaker_classification(string? formFactor, int rate, string name, bool expected)
    {
        var ep = Endpoint("dev", name, formFactor, rate, 2, isDefault: false);
        var result = EndpointClassifier.Classify(ep);
        (result.Kind == EndpointKind.LaptopSpeaker).Should().Be(expected);
    }

    [Fact]
    public void Hdmi_display_is_never_a_laptop_speaker()
    {
        var ep = Endpoint("dev", "NVIDIA High Definition Audio Output", "Speakers", 48_000, 2);
        var result = EndpointClassifier.Classify(ep);
        result.Kind.Should().Be(EndpointKind.Other);
        result.IsOffered.Should().BeTrue();
    }

    [Fact]
    public void Bluetooth_endpoint_is_bluetooth_kind_not_laptop()
    {
        var ep = Endpoint("dev", "Headphones (Croma Speaker)", "Headphones", 48_000, 2, instanceId: "BTHENUM\\dev");
        var result = EndpointClassifier.Classify(ep);
        result.Kind.Should().Be(EndpointKind.Bluetooth);
        result.IsOffered.Should().BeTrue();
    }

    [Fact]
    public void Hands_free_bluetooth_is_never_opened()
    {
        var ep = Endpoint("dev", "Headset (Croma Hands-Free)", "Headset", 16_000, 1, instanceId: "BTHHFENUM\\dev");
        var result = EndpointClassifier.Classify(ep);
        result.IsOffered.Should().BeFalse();
    }

    [Fact]
    public void Usb_audio_is_offered()
    {
        var ep = Endpoint("dev", "USB Audio Device", null, 48_000, 2, enumerator: "USB\\dev");
        var result = EndpointClassifier.Classify(ep);
        result.Kind.Should().Be(EndpointKind.Other);
        result.IsOffered.Should().BeTrue();
    }

    [Fact]
    public void Virtual_cable_is_capture_only()
    {
        var ep = Endpoint("dev", "CABLE Input (VB-Audio Virtual Cable)", "Speakers", 48_000, 2);
        var result = EndpointClassifier.Classify(ep);
        result.Kind.Should().Be(EndpointKind.VirtualCable);
        result.IsOffered.Should().BeFalse();
    }
}
