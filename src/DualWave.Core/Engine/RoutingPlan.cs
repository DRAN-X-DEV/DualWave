using DualWave.Core.Dsp;
using DualWave.Core.Settings;

namespace DualWave.Core.Engine;

/// <summary>Per-output settings used to compute the effective two-speaker plan.</summary>
public sealed record OutputRoutingConfig(
    string Role = OutputRoles.Everything,
    double VolumePct = 100,
    bool Mute = false,
    bool AutoAlign = true,
    double DelayMs = 0,
    double TrimMs = 0,
    double? MeasuredLatencyMs = null,
    bool Enabled = true,
    bool EqEnabled = false,
    double[]? EqBandsDb = null,
    double Balance = 0);

/// <summary>Immutable snapshot of everything the router needs; roles saved in settings are never mutated.</summary>
public sealed record RoutingConfig(
    string Preset = "Standard",
    double MasterVolumePct = 100,
    bool MasterMute = false,
    OutputRoutingConfig? Laptop = null,
    OutputRoutingConfig? Bluetooth = null,
    double DefaultFrontDelayMs = 150,
    double AssumedBluetoothLatencyMs = 170,
    double LatencyProfileBufferMs = 50,
    bool AutoRemap = true,
    bool LoopbackFollowsEndpointVolume = false,
    DspPreset? PresetSettings = null,
    double SurroundIntensityPct = 100,
    double? MeasuredAvLagMs = null,
    double LoudnessDb = 0,
    bool Bypass = false,
    double StereoWidthPct = 0)
{
    public OutputRoutingConfig GetOutput(int index) => index switch
    {
        0 => Laptop ?? new OutputRoutingConfig(),
        1 => Bluetooth ?? new OutputRoutingConfig(),
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    public static RoutingConfig FromSettings(AppSettings settings, TuningConfig tuning, string? preset = null)
    {
        var laptop = settings.Outputs.FirstOrDefault(x => x.Slot.Equals("Laptop", StringComparison.OrdinalIgnoreCase))
            ?? new OutputSettings("Laptop", "", OutputRoles.Front, 100, false, true, 150, 0, null, "LaptopSpeaker", true);
        var bluetooth = settings.Outputs.FirstOrDefault(x => x.Slot.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase))
            ?? new OutputSettings("Bluetooth", "", OutputRoles.SurroundBass, 100, false, true, 0, 0, null, "Bluetooth", true);
        var profileMs = tuning.LatencyProfiles.TryGetValue(settings.LatencyProfile, out var profile) ? profile.BufferMs : 50;
        return new RoutingConfig(
            preset ?? settings.Preset,
            settings.MasterVolumePct,
            settings.MasterMute,
            ToRouting(laptop),
            ToRouting(bluetooth),
            tuning.DefaultFrontDelayMs,
            tuning.AssumedBluetoothLatencyMs,
            profileMs,
            tuning.AutoRemap.Enabled,
            settings.LoopbackFollowsEndpointVolume,
            PresetLibrary.Get(preset ?? settings.Preset, tuning),
            settings.SurroundIntensityPct,
            settings.MeasuredAvLagMs,
            settings.LoudnessDb,
            StereoWidthPct: settings.StereoWidthPct);
    }

    private static OutputRoutingConfig ToRouting(OutputSettings output) =>
        new(output.Role, output.VolumePct, output.Mute, output.AutoAlign, output.DelayMs, output.TrimMs,
            output.MeasuredLatencyMs, output.Enabled, output.EqEnabled,
            output.EqBandsDb?.Take(5).Select(x => Math.Clamp(x, -6, 6)).ToArray(), output.Balance);
}

/// <summary>
/// Computes effective roles and the single v2 alignment. Kept in Core so it is testable without hardware.
/// </summary>
public static class RoutingPlan
{
    public static double HaasMs(string preset) => preset switch
    {
        "CinemaSurround" => 14,
        "NightDialogue" => 8,
        "BassTheatre" => 10,
        "VoiceFocus" => 0,
        "Lite" => 0,
        _ => 0
    };

    /// <summary>True when the preset only changes the Bluetooth feed, which Lite mode never renders.</summary>
    public static bool RequiresFullMode(string preset) => preset is "NightDialogue" or "BassTheatre";

    public static EngineParams Compute(RoutingConfig config, bool laptopRunning, bool bluetoothRunning,
        double captureVolumeScalar = 1, bool captureMuted = false)
    {
        var laptop = config.GetOutput(0);
        var bluetooth = config.GetOutput(1);
        var standard = config.Preset.Equals("Standard", StringComparison.OrdinalIgnoreCase);
        var configuredRoles = standard
            ? [OutputRoles.Everything, OutputRoles.Everything]
            : new[] { laptop.Role, bluetooth.Role };
        var roles = config.AutoRemap
            ? RoleRemapper.Remap(configuredRoles, [laptopRunning, bluetoothRunning])
            : configuredRoles;

        var laptopDelay = LaptopDelay(config, laptop, bluetooth, bluetoothRunning);
        var bluetoothDelay = BluetoothDelay(config, bluetooth, config.SurroundIntensityPct);
        // If calibration finds Bluetooth arriving first, delay that path instead.
        if (laptopRunning && bluetoothRunning && laptop.AutoAlign && bluetooth.AutoAlign &&
            laptop.MeasuredLatencyMs is double laptopMs && bluetooth.MeasuredLatencyMs is double bluetoothMs &&
            laptopMs > bluetoothMs)
        {
            var intensity = Math.Clamp(config.SurroundIntensityPct, 0, 100) / 100;
            bluetoothDelay = Math.Clamp(laptopMs - bluetoothMs + HaasMs(config.Preset) * intensity + bluetooth.TrimMs, 0, 500);
        }
        var useCableVolume = config.LoopbackFollowsEndpointVolume;
        var inputGain = captureMuted ? 0 : useCableVolume ? Math.Clamp(captureVolumeScalar, 0, 1) : 1;
        var master = useCableVolume ? 100 : config.MasterVolumePct;

        return new EngineParams(
            master,
            config.MasterMute,
            config.Preset,
            new OutputParams(laptop.VolumePct, laptop.Mute, laptopDelay, roles[0], laptop.Enabled, laptop.EqEnabled, NormalizeEq(laptop.EqBandsDb), laptop.Balance),
            new OutputParams(bluetooth.VolumePct, bluetooth.Mute, bluetoothDelay, roles[1], bluetooth.Enabled, bluetooth.EqEnabled, NormalizeEq(bluetooth.EqBandsDb), bluetooth.Balance),
            inputGain,
            config.PresetSettings ?? PresetLibrary.Get(config.Preset),
            config.SurroundIntensityPct,
            config.LoudnessDb,
            config.Bypass,
            config.StereoWidthPct);
    }

    private static double[] NormalizeEq(double[]? bands)
    {
        var result = new double[5];
        if (bands is null) return result;
        for (var i = 0; i < Math.Min(5, bands.Length); i++) result[i] = Math.Clamp(bands[i], -6, 6);
        return result;
    }

    public static double EstimateMirrorDelay(double nativeLatencyMs, double fifoMs, double renderQueueMs, double renderBufferMs) =>
        Math.Clamp(nativeLatencyMs - fifoMs - renderQueueMs - renderBufferMs, 0, 500);

    public static double LaptopDelay(RoutingConfig config, OutputRoutingConfig laptop, OutputRoutingConfig bluetooth, bool bluetoothRunning)
    {
        if (!bluetoothRunning) return 0;
        double delay;
        if (!laptop.AutoAlign) delay = laptop.DelayMs;
        else if (bluetooth.MeasuredLatencyMs is null) delay = config.DefaultFrontDelayMs;
        else delay = bluetooth.MeasuredLatencyMs.Value - (laptop.MeasuredLatencyMs ?? config.LatencyProfileBufferMs);
        return Math.Clamp(delay + laptop.TrimMs, 0, 500);
    }

    public static double BluetoothDelay(RoutingConfig config, OutputRoutingConfig bluetooth, double surroundIntensityPct = 100)
    {
        var intensity = Math.Clamp(surroundIntensityPct, 0, 100) / 100;
        var delay = bluetooth.AutoAlign ? HaasMs(config.Preset) * intensity + bluetooth.TrimMs : bluetooth.DelayMs;
        return Math.Clamp(delay, 0, 500);
    }
}
