using DualWave.Core.Dsp;

namespace DualWave.Core.Engine;

public static class OutputRoles
{
    public const string Front = "Front";
    public const string SurroundBass = "SurroundBass";
    public const string Everything = "Everything";
}

public sealed record OutputParams(double VolumePct = 100, bool Mute = false, double DelayMs = 0, string Role = OutputRoles.Everything,
    bool Enabled = true, bool EqEnabled = false, double[]? EqBandsDb = null, double Balance = 0)
{
    public static OutputParams Default { get; } = new();
}

public sealed record EngineParams(double MasterVolumePct = 100, bool MasterMute = false, string Preset = "Standard",
    OutputParams? Laptop = null, OutputParams? Bluetooth = null, double InputGain = 1,
    DspPreset? PresetSettings = null, double SurroundIntensityPct = 100, double LoudnessDb = 0, bool Bypass = false,
    double StereoWidthPct = 0)
{
    public OutputParams GetOutput(int index) => index switch
    {
        0 => Laptop ?? OutputParams.Default,
        1 => Bluetooth ?? OutputParams.Default,
        _ => throw new ArgumentOutOfRangeException(nameof(index))
    };

    public DspPreset EffectivePreset
    {
        get
        {
            var selected = PresetSettings ?? PresetLibrary.Get(Preset);
            return Bypass
                ? PresetLibrary.Standard with
                {
                    OutputLevelTrimDb = selected.OutputLevelTrimDb + PresetLibrary.BypassMatchTrimDb(Preset)
                }
                : selected;
        }
    }
}
