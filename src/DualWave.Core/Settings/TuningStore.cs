using System.Text.Json;

namespace DualWave.Core.Settings;

public sealed class TuningConfig
{
    public int Version { get; set; } = 1;
    public string Renderer { get; set; } = "wasapiout";
    public int SmokeTestSeconds { get; set; } = 2;
    public int OpenRetries { get; set; } = 3;
    public int RetryWaitMs { get; set; } = 1000;
    public DriftTuning Drift { get; set; } = new();
    public ResamplerTuning Resampler { get; set; } = new();
    public DelayTuning Delay { get; set; } = new();
    public Dictionary<string, LatencyProfileTuning> LatencyProfiles { get; set; } = new(StringComparer.OrdinalIgnoreCase) { ["Low"] = new(20, 20), ["Balanced"] = new(50, 40), ["Safe"] = new(120, 80) };
    public double AssumedBluetoothLatencyMs { get; set; } = 170;
    public double DefaultFrontDelayMs { get; set; } = 150;
    public LimiterTuning Limiter { get; set; } = new();
    public double CompressorAutoMakeupFactor { get; set; } = .6;
    public ReverbTuning Reverb { get; set; } = new();
    public AutoRemapTuning AutoRemap { get; set; } = new();
    public BluetoothStressTuning BluetoothStress { get; set; } = new();
    public CalibrationTuning Calibration { get; set; } = new();
    public Dictionary<string, Dictionary<string, JsonElement>> PresetOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public static TuningConfig Load(string path) => JsonSerializer.Deserialize<TuningConfig>(File.ReadAllText(path), JsonOpts) ?? throw new InvalidDataException("Tuning file is empty.");
    public static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true, ReadCommentHandling = JsonCommentHandling.Skip };
}
public sealed class DriftTuning { public double KpPerMs { get; set; } = .0002; public double KiPerMsSec { get; set; } = .00001; public double ClampPpm { get; set; } = 3000; public int UpdateMs { get; set; } = 20; public double FillLpfMs { get; set; } = 200; public double HardResyncMs { get; set; } = 100; }
public sealed class ResamplerTuning { public int Taps { get; set; } = 64; public int Phases { get; set; } = 512; public double KaiserBeta { get; set; } = 8; public double CutoffFactor { get; set; } = .46; }
public sealed class DelayTuning { public double SlewMsPerSec { get; set; } = 10; public int CrossfadeMs { get; set; } = 20; public int CommitDebounceMs { get; set; } = 100; }
public sealed record LatencyProfileTuning(int BufferMs, int FifoTargetMs);
public sealed class LimiterTuning { public double LookaheadMs { get; set; } = 3; public double ReleaseMs { get; set; } = 80; }
public sealed class ReverbTuning { public int[] LengthsAt48K { get; set; } = [1423, 1783, 1973, 2099, 2557, 2879, 3221, 3803]; }
public sealed class AutoRemapTuning { public bool Enabled { get; set; } = true; public int CrossfadeMs { get; set; } = 300; }
public sealed class BluetoothStressTuning { public double WarnXrunsPerMin { get; set; } = 1; public double FailXrunsPerMin { get; set; } = 5; }
public sealed class CalibrationTuning
{
    public int Runs { get; set; } = 5;
    public int RequiredValidRuns { get; set; } = 3;
    public double RecordMs { get; set; } = 2500;
    public double PreRollMs { get; set; } = 250;
    public double BurstDurationMs { get; set; } = 250;
    public double BurstLowHz { get; set; } = 300;
    public double BurstHighHz { get; set; } = 6000;
    public double BurstLevelDb { get; set; } = -20;
    public double GapMs { get; set; } = 250;
    public double PeakToMedianThreshold { get; set; } = 6;
    public double MaxLaptopDelayMs { get; set; } = 500;
    public double ConsistencyToleranceMs { get; set; } = 20;
    public DualWave.Core.Sync.CalibrationOptions ToOptions() => new(
        Math.Clamp(Runs, 1, 20), Math.Clamp(RequiredValidRuns, 1, Math.Clamp(Runs, 1, 20)),
        Math.Clamp(RecordMs, 500, 10000), Math.Clamp(PreRollMs, 0, 2000),
        Math.Clamp(BurstDurationMs, 50, 1000), Math.Clamp(BurstLowHz, 50, 2000),
        Math.Clamp(BurstHighHz, 1000, 12000), Math.Clamp(BurstLevelDb, -60, -3),
        Math.Clamp(GapMs, 0, 2000), Math.Clamp(PeakToMedianThreshold, 2, 100),
        Math.Clamp(MaxLaptopDelayMs, 0, 500), Math.Clamp(ConsistencyToleranceMs, 0, 100));
}

public sealed class TuningStore : IDisposable
{
    private readonly string _path; private readonly FileSystemWatcher _watcher; private readonly Timer _timer;
    private TuningConfig _current;
    public TuningStore(string path)
    {
        _path = path; _current = File.Exists(path) ? TuningConfig.Load(path) : new TuningConfig();
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!; Directory.CreateDirectory(dir);
        _timer = new Timer(_ => Reload(), null, Timeout.Infinite, Timeout.Infinite);
        _watcher = new FileSystemWatcher(dir, Path.GetFileName(path)) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size, EnableRaisingEvents = true };
        _watcher.Changed += Changed; _watcher.Created += Changed; _watcher.Renamed += Renamed;
    }
    public TuningConfig Current => Volatile.Read(ref _current);
    public event Action<Exception>? ReloadError;
    /// <summary>Raised after a successful hot reload so the host can rebuild its routing plan.</summary>
    public event Action<TuningConfig>? Reloaded;
    private void Changed(object sender, FileSystemEventArgs e) => _timer.Change(150, Timeout.Infinite);
    private void Renamed(object sender, RenamedEventArgs e) => _timer.Change(150, Timeout.Infinite);
    private void Reload()
    {
        try
        {
            var next = TuningConfig.Load(_path);
            Volatile.Write(ref _current, next);
            Reloaded?.Invoke(next);
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidDataException) { ReloadError?.Invoke(ex); }
    }
    public void Dispose() { _watcher.Dispose(); _timer.Dispose(); }
}
