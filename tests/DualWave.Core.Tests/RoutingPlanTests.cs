using DualWave.Core.Engine;
using DualWave.Core.Dsp;
using FluentAssertions;

namespace DualWave.Core.Tests;

public class RoutingPlanTests
{
    private static RoutingConfig Config(string preset = "CinemaSurround", OutputRoutingConfig? laptop = null, OutputRoutingConfig? bluetooth = null,
        bool autoRemap = true, bool follows = true, double master = 100) =>
        new(preset, master, false, laptop ?? new OutputRoutingConfig(OutputRoles.Front), bluetooth ?? new OutputRoutingConfig(OutputRoles.SurroundBass),
            AutoRemap: autoRemap, LoopbackFollowsEndpointVolume: follows);

    [Fact]
    public void Standard_forces_everything_and_uses_the_default_laptop_delay_before_calibration()
    {
        var plan = RoutingPlan.Compute(Config("Standard"), laptopRunning: true, bluetoothRunning: true);
        plan.Laptop!.Role.Should().Be(OutputRoles.Everything);
        plan.Bluetooth!.Role.Should().Be(OutputRoles.Everything);
        plan.Laptop.DelayMs.Should().Be(150);
        plan.Bluetooth.DelayMs.Should().Be(0);
    }

    [Fact]
    public void Missing_bluetooth_remaps_laptop_to_everything_and_forces_zero_delay()
    {
        var plan = RoutingPlan.Compute(Config(), laptopRunning: true, bluetoothRunning: false);
        plan.Laptop!.Role.Should().Be(OutputRoles.Everything);
        plan.Laptop.DelayMs.Should().Be(0);
        plan.Bluetooth!.DelayMs.Should().Be(14);
    }

    [Fact]
    public void Measured_latencies_set_the_single_alignment_and_clamp_to_500_ms()
    {
        var measured = Config(bluetooth: new OutputRoutingConfig(OutputRoles.SurroundBass, MeasuredLatencyMs: 200),
            laptop: new OutputRoutingConfig(OutputRoles.Front, MeasuredLatencyMs: 20));
        RoutingPlan.Compute(measured, true, true).Laptop!.DelayMs.Should().Be(180);

        var clamped = Config(bluetooth: new OutputRoutingConfig(OutputRoles.SurroundBass, MeasuredLatencyMs: 900),
            laptop: new OutputRoutingConfig(OutputRoles.Front, MeasuredLatencyMs: 20));
        RoutingPlan.Compute(clamped, true, true).Laptop!.DelayMs.Should().Be(500);

        var negative = Config(bluetooth: new OutputRoutingConfig(OutputRoles.SurroundBass, MeasuredLatencyMs: 50),
            laptop: new OutputRoutingConfig(OutputRoles.Front, MeasuredLatencyMs: 100));
        var reversed = RoutingPlan.Compute(negative, true, true);
        reversed.Laptop!.DelayMs.Should().Be(0);
        reversed.Bluetooth!.DelayMs.Should().Be(64);
        RoutingPlan.Compute(negative, false, true).Bluetooth!.DelayMs.Should().Be(14);
    }

    [Fact]
    public void Manual_delays_override_auto_and_bluetooth_uses_haas_plus_trim()
    {
        var manual = Config(bluetooth: new OutputRoutingConfig(OutputRoles.SurroundBass, AutoAlign: false, DelayMs: 333),
            laptop: new OutputRoutingConfig(OutputRoles.Front, AutoAlign: false, DelayMs: 222));
        var plan = RoutingPlan.Compute(manual, true, true);
        plan.Laptop!.DelayMs.Should().Be(222);
        plan.Bluetooth!.DelayMs.Should().Be(333);

        RoutingPlan.Compute(Config("CinemaSurround", bluetooth: new OutputRoutingConfig(OutputRoles.SurroundBass, TrimMs: 20)), true, true)
            .Bluetooth!.DelayMs.Should().Be(34);
        RoutingPlan.Compute(Config("CinemaSurround", bluetooth: new OutputRoutingConfig(OutputRoles.SurroundBass, TrimMs: -20)), true, true)
            .Bluetooth!.DelayMs.Should().Be(0);
        RoutingPlan.Compute(Config("Standard", bluetooth: new OutputRoutingConfig(OutputRoles.SurroundBass, TrimMs: 10)), true, true)
            .Bluetooth!.DelayMs.Should().Be(10);
    }

    [Fact]
    public void Cable_or_master_volume_is_applied_once()
    {
        var follows = RoutingPlan.Compute(Config(follows: true, master: 80), true, true, captureVolumeScalar: .5, captureMuted: false);
        follows.InputGain.Should().BeApproximately(.5, 1e-9);
        follows.MasterVolumePct.Should().Be(100);

        var compensates = RoutingPlan.Compute(Config(follows: false, master: 80), true, true, captureVolumeScalar: .5, captureMuted: false);
        compensates.InputGain.Should().Be(1);
        compensates.MasterVolumePct.Should().Be(80);

        RoutingPlan.Compute(Config(follows: true), true, true, captureVolumeScalar: .5, captureMuted: true)
            .InputGain.Should().Be(0);
    }

    [Fact]
    public void Auto_remap_can_be_disabled_and_roles_stay_as_configured()
    {
        var plan = RoutingPlan.Compute(Config(autoRemap: false), laptopRunning: true, bluetoothRunning: false);
        plan.Laptop!.Role.Should().Be(OutputRoles.Front);
        plan.Laptop.DelayMs.Should().Be(0);
    }

    [Fact]
    public void Standard_route_keeps_laptop_stereo_and_mixes_bluetooth_to_mono()
    {
        var config = Config("Standard", laptop: new OutputRoutingConfig(OutputRoles.Front, AutoAlign: false, DelayMs: 0),
            bluetooth: new OutputRoutingConfig(OutputRoles.SurroundBass, AutoAlign: false, DelayMs: 0));
        var plan = RoutingPlan.Compute(config, true, true);
        var engine = new AudioEngine(48_000);
        engine.Publish(plan);
        var input = new float[4096];
        var random = new Random(1234);
        for (var i = 0; i < input.Length; i += 2) input[i] = (float)(random.NextDouble() * .9 - .45);

        engine.Process(input);

        var bluetooth = engine.Outputs[1];
        var laptopLeft = 0.0; var laptopRight = 0.0;
        for (var i = 0; i < input.Length; i += 2)
        {
            laptopLeft += engine.Outputs[0][i] * engine.Outputs[0][i];
            laptopRight += engine.Outputs[0][i + 1] * engine.Outputs[0][i + 1];
            bluetooth[i].Should().BeApproximately(bluetooth[i + 1], 1e-6f);
        }
        laptopLeft.Should().BeGreaterThan(laptopRight * 1000);
    }

    [Fact]
    public void Bypass_uses_standard_dsp_but_keeps_the_selected_preset_level_match()
    {
        var preset = DualWave.Core.Dsp.PresetLibrary.Cinema;
        var plan = RoutingPlan.Compute(Config("CinemaSurround") with { PresetSettings = preset, Bypass = true }, true, true);

        plan.Bypass.Should().BeTrue();
        plan.EffectivePreset.Name.Should().Be("Standard");
        plan.EffectivePreset.HaasMs.Should().Be(0);
        plan.EffectivePreset.OutputLevelTrimDb.Should().BeApproximately(
            preset.OutputLevelTrimDb + PresetLibrary.BypassMatchTrimDb("CinemaSurround"), 1e-9);
    }

    [Fact]
    public void Speaker_eq_is_limited_to_five_bands_within_six_db()
    {
        var config = Config() with
        {
            Laptop = new OutputRoutingConfig(OutputRoles.Front, EqEnabled: true, EqBandsDb: [9, -9, 1, 2, 3, 4])
        };
        var eq = RoutingPlan.Compute(config, true, true).Laptop!;
        eq.EqEnabled.Should().BeTrue();
        eq.EqBandsDb.Should().Equal(6, -6, 1, 2, 3);
    }
}
