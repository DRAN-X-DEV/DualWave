using System.Text.Json;
using DualWave.Core.Settings;

namespace DualWave.Core.Dsp;

/// <summary>All preset values are starting points; tuning.json presetOverrides can replace any field.</summary>
public sealed record DspPreset
{
    public string Name { get; init; } = "Standard";
    public double FrontWidth { get; init; } = 1;
    public double SideShelfDb { get; init; }
    public double HaasMs { get; init; }
    public double Kd { get; init; }
    public double FrontDialogueDb { get; init; }
    public double FrontMidDb { get; init; }
    public double FrontStereoBleed { get; init; } = .3;
    public double AmbienceDb { get; init; }
    public double BtMidGainDb { get; init; }
    public double SurroundGainDb { get; init; }
    public double ReverbWetDb { get; init; } = -120;
    public double ReverbRt60 { get; init; } = .5;
    public double ReverbPreDelayMs { get; init; } = 20;
    public double ReverbDampHz { get; init; } = 5000;
    public double PresenceDb { get; init; }
    public bool CompressorEnabled { get; init; }
    public double CompressorThresholdDb { get; init; } = -32;
    public double CompressorRatio { get; init; } = 4;
    public double CompressorKneeDb { get; init; } = 6;
    public double CompressorAttackMs { get; init; } = 8;
    public double CompressorReleaseMs { get; init; } = 250;
    public double BassGainDb { get; init; }
    public bool BassEnhancerEnabled { get; init; }
    public double BassHarmonicsDb { get; init; } = -10;
    public double BassDrive { get; init; } = 3;
    public double LimiterCeilingDb { get; init; } = -1;
    public double OutputLevelTrimDb { get; init; }
    public double BluetoothHighPassHz { get; init; } = 60;
    /// <summary>Corner of the laptop-side high-pass. Lite mode uses 180 Hz so the laptop copy
    /// does not double the low end that the Bluetooth speaker already plays.</summary>
    public double LaptopHighPassHz { get; init; } = 150;
}

public static class PresetLibrary
{
    /// <summary>Pink-noise trim matching Standard on the default Front/Surround roles with both outputs active.</summary>
    public static double BypassMatchTrimDb(string? preset) => preset switch
    {
        "CinemaSurround" => -2.11,
        "NightDialogue" => -5.96,
        "BassTheatre" => 1.44,
        "VoiceFocus" => -5.32,
        "Lite" => 0.85,
        _ => 0
    };

    /// <summary>Presets that Lite mode can render. Night and Bass change the Bluetooth feed,
    /// which Lite mode never processes because Windows plays the speaker natively.</summary>
    public static bool IsAvailableInLiteMode(string? preset) => preset is "Balanced" or "Lite" or "Standard"
        or "CinemaSurround" or "VoiceFocus";

    public static DspPreset Standard { get; } = new()
    {
        Name = "Standard",
        FrontWidth = 1,
        FrontDialogueDb = 0,
        Kd = 0,
        BtMidGainDb = 0,
        SurroundGainDb = 0,
        HaasMs = 0,
        ReverbWetDb = -120,
        BassGainDb = 0,
        PresenceDb = 0,
        LimiterCeilingDb = -0.5,
        OutputLevelTrimDb = 0
    };

    public static DspPreset Balanced { get; } = Standard with { Name = "Balanced" };

    public static DspPreset Cinema { get; } = new()
    {
        Name = "CinemaSurround",
        FrontWidth = .8,
        FrontDialogueDb = 3,
        Kd = .6,
        BtMidGainDb = -12,
        SurroundGainDb = 0,
        HaasMs = 14,
        ReverbWetDb = -14,
        ReverbRt60 = .5,
        ReverbPreDelayMs = 20,
        ReverbDampHz = 5000,
        BassGainDb = 0,
        PresenceDb = 0,
        LimiterCeilingDb = -0.5,
        OutputLevelTrimDb = 2.18
    };

    public static DspPreset Night { get; } = new()
    {
        Name = "NightDialogue",
        FrontWidth = .6,
        FrontDialogueDb = 6,
        Kd = .8,
        BtMidGainDb = -18,
        SurroundGainDb = -9,
        HaasMs = 8,
        ReverbWetDb = -120,
        BassGainDb = -4,
        CompressorEnabled = true,
        CompressorThresholdDb = -32,
        CompressorRatio = 4,
        CompressorKneeDb = 6,
        CompressorAttackMs = 8,
        CompressorReleaseMs = 250,
        PresenceDb = 3,
        LimiterCeilingDb = -0.5,
        OutputLevelTrimDb = 6.02
    };

    public static DspPreset Bass { get; } = new()
    {
        Name = "BassTheatre",
        FrontWidth = 1,
        FrontDialogueDb = 1,
        Kd = .4,
        BtMidGainDb = -9,
        SurroundGainDb = -6,
        HaasMs = 10,
        ReverbWetDb = -20,
        ReverbRt60 = .4,
        ReverbPreDelayMs = 20,
        ReverbDampHz = 5000,
        BassGainDb = 4,
        BassEnhancerEnabled = true,
        BassHarmonicsDb = -10,
        BassDrive = 3,
        PresenceDb = 0,
        LimiterCeilingDb = -0.5,
        BluetoothHighPassHz = 45,
        OutputLevelTrimDb = -1.37
    };

    public static DspPreset Voice { get; } = new()
    {
        Name = "VoiceFocus",
        FrontWidth = .55,
        FrontDialogueDb = 6,
        Kd = .85,
        BtMidGainDb = -18,
        SurroundGainDb = -9,
        AmbienceDb = -6,
        ReverbWetDb = -120,
        PresenceDb = 2,
        CompressorEnabled = true,
        CompressorThresholdDb = -34,
        CompressorRatio = 3,
        CompressorKneeDb = 6,
        CompressorAttackMs = 10,
        CompressorReleaseMs = 350,
        LimiterCeilingDb = -0.5,
        OutputLevelTrimDb = 5.39
    };

    /// <summary>
    /// Lite mode profile. Windows plays the Bluetooth speaker natively, so DualWave only renders
    /// the delayed laptop copy. That copy gets a dialogue boost, a wider image, and a 180 Hz
    /// high-pass so it does not double the low end the speaker already plays. The level trim
    /// keeps it matched to the Standard path for a fair A/B comparison.
    /// </summary>
    public static DspPreset Lite { get; } = new()
    {
        Name = "Lite",
        FrontWidth = 1.15,
        FrontDialogueDb = 3,
        Kd = .5,
        BtMidGainDb = 0,
        SurroundGainDb = 0,
        HaasMs = 0,
        ReverbWetDb = -120,
        BassGainDb = 0,
        PresenceDb = 1,
        LimiterCeilingDb = -0.5,
        BluetoothHighPassHz = 60,
        LaptopHighPassHz = 180,
        OutputLevelTrimDb = -0.76
    };

    public static DspPreset Get(string? name, TuningConfig? tuning = null)
    {
        var preset = (name ?? "Standard") switch
        {
            "CinemaSurround" => Cinema,
            "NightDialogue" => Night,
            "BassTheatre" => Bass,
            "VoiceFocus" => Voice,
            "Balanced" => Balanced,
            "Lite" => Lite,
            _ => Standard
        };
        if (tuning is null || !tuning.PresetOverrides.TryGetValue(preset.Name, out var overrides)) return preset;
        foreach (var pair in overrides) preset = Apply(preset, pair.Key, pair.Value);
        return preset;
    }

    private static DspPreset Apply(DspPreset preset, string key, JsonElement value)
    {
        double Number() => value.ValueKind == JsonValueKind.Number ? value.GetDouble() : double.NaN;
        bool Boolean() => value.ValueKind is JsonValueKind.True or JsonValueKind.False && value.GetBoolean();
        var n = Number();
        return key.ToLowerInvariant() switch
        {
            "width" when !double.IsNaN(n) => preset with { FrontWidth = n },
            "sideshelfdb" when !double.IsNaN(n) => preset with { SideShelfDb = n },
            "haasms" when !double.IsNaN(n) => preset with { HaasMs = n },
            "surrounddialoguekeep" or "kd" when !double.IsNaN(n) => preset with { Kd = n },
            "frontdialoguedb" when !double.IsNaN(n) => preset with { FrontDialogueDb = n },
            "frontmiddb" when !double.IsNaN(n) => preset with { FrontMidDb = n },
            "frontstereobleed" when !double.IsNaN(n) => preset with { FrontStereoBleed = n },
            "ambiencedb" when !double.IsNaN(n) => preset with { AmbienceDb = n },
            "btmidgaindb" when !double.IsNaN(n) => preset with { BtMidGainDb = n },
            "surroundgaindb" when !double.IsNaN(n) => preset with { SurroundGainDb = n },
            "reverbwetdb" when !double.IsNaN(n) => preset with { ReverbWetDb = n },
            "reverbrt60" when !double.IsNaN(n) => preset with { ReverbRt60 = n },
            "reverbpredelayms" when !double.IsNaN(n) => preset with { ReverbPreDelayMs = n },
            "reverbdamphz" when !double.IsNaN(n) => preset with { ReverbDampHz = n },
            "presencedb" when !double.IsNaN(n) => preset with { PresenceDb = n },
            "compressor" => preset with { CompressorEnabled = Boolean() },
            "bassgaindb" or "basstrimdb" when !double.IsNaN(n) => preset with { BassGainDb = n },
            "bassenhancer" => preset with { BassEnhancerEnabled = Boolean() },
            "basharmonicsdb" or "bassharmonicsdb" when !double.IsNaN(n) => preset with { BassHarmonicsDb = n },
            "bassdrive" when !double.IsNaN(n) => preset with { BassDrive = n },
            "limiterceilingdb" when !double.IsNaN(n) => preset with { LimiterCeilingDb = n },
            "outputleveltrimdb" when !double.IsNaN(n) => preset with { OutputLevelTrimDb = n },
            "bluetoothhighpasshz" when !double.IsNaN(n) => preset with { BluetoothHighPassHz = n },
            "laptophighpasshz" when !double.IsNaN(n) => preset with { LaptopHighPassHz = n },
            _ => preset
        };
    }
}
