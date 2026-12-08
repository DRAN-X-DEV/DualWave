namespace DualWave.Core.Settings;

public sealed class AppSettings
{
    private double _loudnessDb;
    private double _stereoWidthPct;
    public int Version { get; set; } = 2;
    public string CaptureEndpointId { get; set; } = "";
    public bool KeepCableAsDefault { get; set; } = true;
    public List<OutputSettings> Outputs { get; set; } =
    [
        new("Laptop", "", "Front", 100, false, true, 150, 0, null, "LaptopSpeaker", true, null),
        new("Bluetooth", "", "SurroundBass", 100, false, true, 0, 0, null, "Bluetooth", true, null)
    ];
    public double MasterVolumePct { get; set; } = 100;
    public double LoudnessDb { get => _loudnessDb; set => _loudnessDb = Math.Clamp(value, 0, 9); }
    public bool MasterMute { get; set; }
    public string Preset { get; set; } = "Balanced";
    public double SurroundIntensityPct { get; set; } = 100;
    public double StereoWidthPct { get => _stereoWidthPct; set => _stereoWidthPct = Math.Clamp(value, 0, 100); }
    public string LatencyProfile { get; set; } = "Balanced";
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; } = true;
    public bool CloseToTray { get; set; } = true;
    public bool WizardCompleted { get; set; }
    public bool LoopbackFollowsEndpointVolume { get; set; }
    /// <summary>Forces Lite mode even when a virtual cable is installed.</summary>
    public bool ForceLiteMode { get; set; }
    /// <summary>User-defined names keyed by the stable Windows endpoint ID.</summary>
    public Dictionary<string, string> DeviceNames { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public string Appearance { get; set; } = "Auto";
    public double? MeasuredAvLagMs { get; set; }
    public WindowSettings Window { get; set; } = new();
}

public sealed record OutputSettings(
    string Slot,
    string EndpointId,
    string Role,
    double VolumePct,
    bool Mute,
    bool AutoAlign,
    double DelayMs,
    double TrimMs,
    double? MeasuredLatencyMs,
    string DeviceType,
    bool Enabled,
    int? Strategy = null,
    bool EqEnabled = false,
    double[]? EqBandsDb = null,
    double Balance = 0);

public sealed class WindowSettings
{
    public int? X { get; set; }
    public int? Y { get; set; }
    public int W { get; set; } = 760;
    public int H { get; set; } = 600;
}
