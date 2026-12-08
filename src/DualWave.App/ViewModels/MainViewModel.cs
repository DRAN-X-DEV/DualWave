using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using System.IO;
using DualWave.App.Controls;
using DualWave.App.Services;
using DualWave.Core.Abstractions;
using DualWave.Core.Dsp;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Core.Sync;

namespace DualWave.App.ViewModels;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly IAudioHost _host;
    private readonly DispatcherTimer _timer;
    private double _laptopLevel, _bluetoothLevel, _laptopPeak, _bluetoothPeak;
    private bool _isCalibrating;
    private string _calibrationStatus = "";
    private double _calibrationFraction;
    private string _calibrationResult = "";
    private bool _initialized;
    private int _tick;
    private int _disposed;

    public MainViewModel(IAudioHost host)
    {
        _host = host;
        _host.Changed += OnHostChanged;
        _host.BluetoothSwitchOffered += OnBluetoothSwitchOffered;
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _timer.Tick += OnTick;
        _timer.Start();
    }

    public IAudioHost Host => _host;
    public AppSettings Settings => _host.Settings;
    public DeviceDisplay LaptopDisplay => _host.GetDeviceDisplay(0);
    public DeviceDisplay BluetoothDisplay => _host.GetDeviceDisplay(1);
    public string LaptopName => LaptopDisplay.DisplayName;
    public string BluetoothName => BluetoothDisplay.DisplayName;
    public string LaptopFullName => LaptopDisplay.FullName;
    public string BluetoothFullName => BluetoothDisplay.FullName;
    public string LaptopSubtitle => LaptopDisplay.Subtitle;
    public string BluetoothSubtitle => BluetoothDisplay.Subtitle;
    public string LaptopIcon => LaptopDisplay.Icon;
    public string BluetoothIcon => BluetoothDisplay.Icon;
    public bool BluetoothPresent => _host.BluetoothEndpointPresent;
    public bool IsInitialized => _initialized;
    public bool IsCalibrating { get => _isCalibrating; private set => Set(ref _isCalibrating, value); }
    public string CalibrationStatus { get => _calibrationStatus; private set => Set(ref _calibrationStatus, value); }
    public double CalibrationFraction { get => _calibrationFraction; private set => Set(ref _calibrationFraction, value); }
    public string CalibrationResult { get => _calibrationResult; private set => Set(ref _calibrationResult, value); }

    public string StatusHeadline
    {
        get
        {
            if (!_initialized) return "Starting DualWave…";
            if (NeedsCable) return "Let's get DualWave set up";
            if (_host.IsPaused) return "Paused";
            if (IsCalibrating) return "Listening to your speakers…";
            if (_host.BluetoothReconnecting) return $"Reconnecting to {BluetoothName}…";
            if (_host.BothRunning && BluetoothPresent) return "Both outputs ready";
            if (_host.LaptopRunning) return $"{LaptopName} is ready";
            if (_host.BluetoothRunning && BluetoothPresent) return $"{BluetoothName} is ready";
            if (!BluetoothPresent) return "Secondary output unavailable";
            return "Audio is starting…";
        }
    }

    public string StatusDetail
    {
        get
        {
            if (NeedsCable) return "A virtual cable lets DualWave hear Windows audio.";
            if (_host.IsPaused) return "Windows is using your normal speakers.";
            if (IsCalibrating) return "Keep the room quiet for a few seconds.";
            if (!BluetoothPresent) return $"Reconnect {BluetoothName} or choose another output.";
            if (_host.BluetoothReconnecting) return $"Retrying {BluetoothName}. You can also choose another output.";
            if (_host.BothRunning) return "Play something to check that you can hear both outputs.";
            return _host.Error ?? "Checking your outputs…";
        }
    }

    public string FooterNote => _host.IsPaused ? "Paused" : "";
    public string EffectsScope => IsLiteMode
        ? $"Effects apply to {LaptopName}. Windows plays {BluetoothName} directly."
        : $"Effects apply to {LaptopName} and {BluetoothName} according to their selected roles.";

    public string AvLagText
    {
        get
        {
            var lag = _host.EstimateAvLagMs();
            if (lag <= 0 || !_host.BluetoothRunning) return "";
            var value = Math.Round(lag, MidpointRounding.AwayFromZero);
            return Settings.MeasuredAvLagMs is > 0
                ? $"Audio is {value:0} ms behind video (measured) — tap for player help"
                : $"Audio is about {value:0} ms behind video (estimate) — tap to measure";
        }
    }

    public bool ShowAvLag => AvLagText.Length > 0;
    public bool IsPaused => _host.IsPaused;
    public bool IsLiteMode => _host.IsLiteMode;
    public string CaptureModeName => _host.CaptureModeName;
    public bool ShowNightAndBassPresets => !IsLiteMode;
    /// <summary>True when the user can pick between several connected Bluetooth speakers.</summary>
    public bool ShowBluetoothPicker => BluetoothPickerEntries.Count > 1;
    public IReadOnlyList<(string Id, string DisplayName)> BluetoothPickerEntries => _bluetoothPickerEntries;
    private IReadOnlyList<(string Id, string DisplayName)> _bluetoothPickerEntries = [];

    /// <summary>True when the Bluetooth speaker is gone and the card should offer a Connect button.</summary>
    public bool ShowBluetoothConnect => !_host.IsPaused && (!BluetoothPresent || _host.BluetoothReconnecting);
    public string SecondaryRecoveryTitle => _host.BluetoothReconnecting
        ? $"Reconnecting to {BluetoothName}"
        : $"{BluetoothName} is unavailable";

    public bool NeedsCable => _initialized && !IsLiteMode && _host.CableEndpoint is null;
    public bool HasError => !string.IsNullOrWhiteSpace(_host.Error);
    public string ErrorText => _host.Error ?? "";
    public string DiagnosticsText => _host.DiagnosticsText;
    public string LaptopStatus => _host.IsPaused ? "Paused" : LaptopDisplay.Status;
    public string BluetoothStatus => _host.IsPaused ? "Paused" : !BluetoothPresent ? "Secondary output disconnected" : BluetoothDisplay.Status;
    public string BluetoothMonitorStatus => _host.BluetoothMonitorStatus;
    public int? BluetoothBatteryPercent => _host.BluetoothBatteryPercent;
    public string BluetoothBatteryText => _host.BluetoothBatteryPercent is int battery ? $"Battery {battery}%" : "";
    public string BluetoothBatteryShortText => _host.BluetoothBatteryPercent is int battery ? $"{battery}%" : "—";
    public SpeakerState LaptopState => _host.LaptopRunning ? SpeakerState.Connected : SpeakerState.Off;
    public SpeakerState BluetoothState => !BluetoothPresent ? SpeakerState.Off : _host.BluetoothRunning ? SpeakerState.Connected : SpeakerState.Reconnecting;
    public double LaptopLevel { get => _laptopLevel; private set => Set(ref _laptopLevel, value); }
    public double BluetoothLevel { get => _bluetoothLevel; private set => Set(ref _bluetoothLevel, value); }
    public double LaptopPeak { get => _laptopPeak; private set => Set(ref _laptopPeak, value); }
    public double BluetoothPeak { get => _bluetoothPeak; private set => Set(ref _bluetoothPeak, value); }

    private bool UsesWindowsVolume => _host is RealAudioHost;

    private (double Percent, bool Muted)? ReadWindowsVolume(int? output = null)
    {
        var endpoint = output is int index ? Settings.Outputs[index].EndpointId : null;
        if (!UsesWindowsVolume || (output.HasValue && string.IsNullOrWhiteSpace(endpoint))) return null;
        try { return DualWave.Windows.WindowsOutputVolume.Read(endpoint); }
        catch (System.Runtime.InteropServices.COMException) { return null; }
    }

    private void ChangeWindowsVolume(int? output, double? level = null, bool? muted = null)
    {
        var endpoint = output is int index ? Settings.Outputs[index].EndpointId : null;
        if (output.HasValue && string.IsNullOrWhiteSpace(endpoint)) return;
        try
        {
            if (level is double percent) DualWave.Windows.WindowsOutputVolume.SetLevel(endpoint, percent);
            if (muted is bool mute) DualWave.Windows.WindowsOutputVolume.SetMute(endpoint, mute);
        }
        catch (System.Runtime.InteropServices.COMException)
        {
            ToastRequested?.Invoke("Windows volume is unavailable. Reconnect the speaker and try again.");
        }
    }

    public double MasterVolume
    {
        get => ReadWindowsVolume()?.Percent ?? (UsesWindowsVolume ? 0 : Settings.MasterVolumePct);
        set { if (UsesWindowsVolume) ChangeWindowsVolume(null, level: value); else _host.SetMasterVolume(value); OnPropertyChanged(nameof(MasterVolumeText)); }
    }
    public string MasterVolumeText => $"{MasterVolume:0}%";
    public bool MasterMute
    {
        get => ReadWindowsVolume()?.Muted ?? Settings.MasterMute;
        set { if (UsesWindowsVolume) ChangeWindowsVolume(null, muted: value); else _host.SetMasterMute(value); OnPropertyChanged(); OnPropertyChanged(nameof(MuteGlyph)); }
    }
    public string MuteGlyph => MasterMute ? "\uE74F" : "\uE767";

    public string Preset
    {
        get => Settings.Preset;
        set
        {
            if (IsLiteMode && !PresetLibrary.IsAvailableInLiteMode(value)) return;
            if (string.Equals(value, Settings.Preset, StringComparison.Ordinal)) return;
            _host.SetPreset(value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(ShowSurround));
            OnPropertyChanged(nameof(IsCinema));
            OnPropertyChanged(nameof(IsNight));
            OnPropertyChanged(nameof(IsBass));
            OnPropertyChanged(nameof(IsStandard));
            OnPropertyChanged(nameof(IsMusic));
            OnPropertyChanged(nameof(IsMovie));
            OnPropertyChanged(nameof(IsVoice));
            OnPropertyChanged(nameof(IsBalanced));
        }
    }
    public bool ShowSurround => Preset is "CinemaSurround" or "BassTheatre";
    public bool IsStandard => IsMusic;
    public bool IsMusic => Preset == "Standard";
    public bool IsCinema => IsMovie;
    public bool IsMovie => Preset == "CinemaSurround";
    public bool IsNight => Preset == "NightDialogue";
    public bool IsBass => Preset == "BassTheatre";
    public bool IsVoice => Preset == "VoiceFocus";
    public bool IsBalanced => Preset == "Balanced";

    /// <summary>True when the current preset cannot run with direct Windows playback and must fall back.</summary>
    public bool PresetNeedsFallback => IsLiteMode && !PresetLibrary.IsAvailableInLiteMode(Preset);
    public bool IsBypassed => _host.IsBypassed;
    public string AbButtonText => IsBypassed ? "Bypass active · switch to Processed" : "A/B · Processed";
    public double Surround
    {
        get => Settings.SurroundIntensityPct;
        set { if (Math.Abs(value - Settings.SurroundIntensityPct) < 0.01) return; _host.SetSurroundIntensity(value); OnPropertyChanged(); OnPropertyChanged(nameof(SurroundText)); }
    }
    public string SurroundText => $"{Math.Round(Settings.SurroundIntensityPct):0}%";
    public double StereoWidth
    {
        get => Settings.StereoWidthPct;
        set { if (Math.Abs(value - Settings.StereoWidthPct) < 0.01) return; _host.SetStereoWidth(value); OnPropertyChanged(); OnPropertyChanged(nameof(StereoWidthText)); }
    }
    public string StereoWidthText => $"{Math.Round(Settings.StereoWidthPct):0}%";
    public string MonoCompatibilityText => $"Digital mono fold-down change: {DualWave.Core.Dsp.SpatialRouter.MonoFoldDownChangeDb(Settings.StereoWidthPct):+0.00;-0.00;0.00} dB (room not measured)";

    public double LaptopVolume
    {
        get => ReadWindowsVolume(0)?.Percent ?? (UsesWindowsVolume ? 0 : Settings.Outputs[0].VolumePct);
        set { if (UsesWindowsVolume) ChangeWindowsVolume(0, level: value); else _host.SetOutputVolume(0, value); OnPropertyChanged(); OnPropertyChanged(nameof(LaptopVolumeText)); }
    }
    public double BluetoothVolume
    {
        get => ReadWindowsVolume(1)?.Percent ?? (UsesWindowsVolume ? 0 : Settings.Outputs[1].VolumePct);
        set { if (UsesWindowsVolume) ChangeWindowsVolume(1, level: value); else _host.SetOutputVolume(1, value); OnPropertyChanged(); OnPropertyChanged(nameof(BluetoothVolumeText)); }
    }
    public string LaptopVolumeText => $"{Math.Round(Settings.Outputs[0].VolumePct):0}%";
    public string BluetoothVolumeText => $"{Math.Round(Settings.Outputs[1].VolumePct):0}%";
    public bool LaptopMute
    {
        get => ReadWindowsVolume(0)?.Muted ?? Settings.Outputs[0].Mute;
        set { if (UsesWindowsVolume) ChangeWindowsVolume(0, muted: value); else _host.SetOutputMute(0, value); OnPropertyChanged(); }
    }
    public bool BluetoothMute
    {
        get => ReadWindowsVolume(1)?.Muted ?? Settings.Outputs[1].Mute;
        set { if (UsesWindowsVolume) ChangeWindowsVolume(1, muted: value); else _host.SetOutputMute(1, value); OnPropertyChanged(); }
    }
    public bool LaptopSolo
    {
        get => _host.SoloSlot == 0;
        set
        {
            if (value == LaptopSolo) return;
            _host.SetOutputSolo(0, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(BluetoothSolo));
            OnPropertyChanged(nameof(LaptopMute));
            OnPropertyChanged(nameof(BluetoothMute));
        }
    }
    public bool BluetoothSolo
    {
        get => _host.SoloSlot == 1;
        set
        {
            if (value == BluetoothSolo) return;
            _host.SetOutputSolo(1, value);
            OnPropertyChanged();
            OnPropertyChanged(nameof(LaptopSolo));
            OnPropertyChanged(nameof(LaptopMute));
            OnPropertyChanged(nameof(BluetoothMute));
        }
    }
    public string LaptopRoleDisplay => Settings.Outputs[0].Role == OutputRoles.Front ? "Front" : "Everything";
    public string BluetoothRoleDisplay => Settings.Outputs[1].Role == OutputRoles.SurroundBass ? "Surround & Bass" : "Everything";
    public bool LaptopAutoAlign
    {
        get => Settings.Outputs[0].AutoAlign;
        set { if (value == Settings.Outputs[0].AutoAlign) return; _host.SetAutoAlign(0, value); OnPropertyChanged(); OnPropertyChanged(nameof(LaptopDelay)); }
    }
    public bool BluetoothAutoAlign
    {
        get => Settings.Outputs[1].AutoAlign;
        set { if (value == Settings.Outputs[1].AutoAlign) return; _host.SetAutoAlign(1, value); OnPropertyChanged(); OnPropertyChanged(nameof(BluetoothDelay)); }
    }
    public double LaptopDelay
    {
        get => _host.Plan.Laptop?.DelayMs ?? 0;
        set
        {
            var current = Settings.Outputs[0].AutoAlign ? _host.Plan.Laptop?.DelayMs ?? 0 : Settings.Outputs[0].DelayMs;
            if (Math.Abs(value - current) < 0.01) return;
            if (Settings.Outputs[0].AutoAlign) _host.SetAutoAlign(0, false);
            _host.SetDelay(0, value);
            OnPropertyChanged(); OnPropertyChanged(nameof(LaptopDelayText)); OnPropertyChanged(nameof(LaptopAutoAlign));
        }
    }
    public string LaptopDelayText => $"{Math.Round(LaptopDelay):0} ms";
    public double BluetoothDelay
    {
        get => _host.Plan.Bluetooth?.DelayMs ?? 0;
        set
        {
            if (Math.Abs(value - Settings.Outputs[1].DelayMs) < 0.01) return;
            if (Settings.Outputs[1].AutoAlign) _host.SetAutoAlign(1, false);
            _host.SetDelay(1, value);
            OnPropertyChanged(); OnPropertyChanged(nameof(BluetoothDelayText)); OnPropertyChanged(nameof(BluetoothAutoAlign));
        }
    }
    public string BluetoothDelayText => $"{Math.Round(BluetoothDelay):0} ms";
    public double BluetoothTrim
    {
        get => Settings.Outputs[1].TrimMs;
        set { if (Math.Abs(value - Settings.Outputs[1].TrimMs) < 0.01) return; _host.SetTrim(1, value); OnPropertyChanged(); OnPropertyChanged(nameof(BluetoothTrimText)); }
    }
    public string BluetoothTrimText => $"{Settings.Outputs[1].TrimMs:+0;-0;0} ms";

    public string MeasuredLatencyText
    {
        get
        {
            var laptop = Settings.Outputs[0].MeasuredLatencyMs;
            var bluetooth = Settings.Outputs[1].MeasuredLatencyMs;
            if (laptop is null && bluetooth is null) return "Not measured yet";
            return $"Primary {laptop:0} ms · Secondary {bluetooth:0} ms";
        }
    }

    public string LatencyProfile
    {
        get => Settings.LatencyProfile;
        set { if (value == Settings.LatencyProfile) return; _host.SetLatencyProfile(value); OnPropertyChanged(); }
    }
    public string Appearance
    {
        get => Settings.Appearance;
        set { if (value == Settings.Appearance) return; _host.SetAppearance(value); OnPropertyChanged(); }
    }
    public bool StartWithWindows
    {
        get => Settings.StartWithWindows;
        set { if (value == Settings.StartWithWindows) return; _host.SetStartWithWindows(value); OnPropertyChanged(); }
    }
    public bool StartMinimized
    {
        get => Settings.StartMinimized;
        set { if (value == Settings.StartMinimized) return; _host.SetStartMinimized(value); OnPropertyChanged(); }
    }
    public bool CloseToTray
    {
        get => Settings.CloseToTray;
        set { if (value == Settings.CloseToTray) return; _host.SetCloseToTray(value); OnPropertyChanged(); }
    }
    public bool KeepCableAsDefault
    {
        get => Settings.KeepCableAsDefault;
        set { if (value == Settings.KeepCableAsDefault) return; _host.SetKeepCableAsDefault(value); OnPropertyChanged(); }
    }
    public bool ForceLiteMode
    {
        get => Settings.ForceLiteMode;
        set { if (value == Settings.ForceLiteMode) return; _host.SetForceLiteMode(value); RefreshAll(); }
    }

    public bool LoopbackFollowsEndpointVolume
    {
        get => Settings.LoopbackFollowsEndpointVolume;
        set { if (value == Settings.LoopbackFollowsEndpointVolume) return; _host.SetLoopbackFollowsEndpointVolume(value); OnPropertyChanged(); }
    }

    public event Action<string>? ToastRequested;
    public event Action<string, string, Func<Task>>? ActionToastRequested;
    public event Action? SetupRequested;

    public async Task InitializeAsync()
    {
        await _host.InitializeAsync().ConfigureAwait(true);
        _initialized = true;
        RefreshAll();
    }

    public void RefreshAll()
    {
        UpdateBluetoothPicker();
        OnPropertyChanged(string.Empty);
    }

    private void UpdateBluetoothPicker()
    {
        var entries = _host.GetBluetoothCandidates();
        if (entries.Count == _bluetoothPickerEntries.Count &&
            entries.Select(x => x.Id).SequenceEqual(_bluetoothPickerEntries.Select(x => x.Id))) return;
        _bluetoothPickerEntries = entries;
        OnPropertyChanged(nameof(BluetoothPickerEntries));
        OnPropertyChanged(nameof(ShowBluetoothPicker));
    }

    /// <summary>Switches the Bluetooth slot to another connected speaker.</summary>
    public void SelectBluetoothSpeaker(string endpointId)
    {
        if (string.IsNullOrWhiteSpace(endpointId)) return;
        ApplyEndpoint(1, endpointId);
        ToastRequested?.Invoke("Secondary output selected.");
    }

    /// <summary>Stops the 30 fps meter loop while the window is hidden to keep idle CPU near zero.</summary>
    public void SetWindowVisible(bool visible)
    {
        if (visible)
        {
            if (!_timer.IsEnabled) _timer.Start();
            RefreshAll();
        }
        else if (_timer.IsEnabled)
        {
            _timer.Stop();
        }
    }

    public void SetPreset(string preset) => Preset = preset;
    public void ToggleBypass()
    {
        _host.SetBypass(!_host.IsBypassed);
        OnPropertyChanged(nameof(IsBypassed));
        OnPropertyChanged(nameof(AbButtonText));
        RefreshAll();
    }
    public void SetOutputEq(int index, bool? enabled = null, int? band = null, double? gainDb = null, bool reset = false) =>
        _host.SetOutputEq(index, enabled, band, gainDb, reset);

    public Task<(double[] GainsDb, string Microphone)> AutoTuneOutputEqAsync(int index, CancellationToken token = default) =>
        _host.AutoTuneOutputEqAsync(index, token);

    public void SetLaptopRole(string display)
    {
        _host.SetOutputRole(0, display == "Front" ? OutputRoles.Front : OutputRoles.Everything);
        OnPropertyChanged(nameof(LaptopRoleDisplay));
    }

    public void SetBluetoothRole(string display)
    {
        _host.SetOutputRole(1, display == "Surround & Bass" ? OutputRoles.SurroundBass : OutputRoles.Everything);
        OnPropertyChanged(nameof(BluetoothRoleDisplay));
    }

    public void AdjustLaptopDelay(double delta) => LaptopDelay = Math.Clamp(LaptopDelay + delta, 0, 500);
    public void AdjustBluetoothDelay(double delta) => BluetoothDelay = Math.Clamp(BluetoothDelay + delta, 0, 500);
    public void AdjustTrim(double delta) => BluetoothTrim = Math.Clamp(BluetoothTrim + delta, -100, 100);

    public async Task FixSyncAsync(CancellationToken token = default)
    {
        if (IsCalibrating) return;
        if (_host.IsLiteMode)
        {
            const string message = "Automatic sync calibration is unavailable with direct Windows playback. Windows plays directly to the secondary output, so DualWave cannot send a test burst to measure it.";
            CalibrationStatus = "Automatic calibration unavailable with direct Windows playback.";
            CalibrationResult = message;
            ToastRequested?.Invoke(message);
            return;
        }
        if (!_host.BothRunning)
        {
            ToastRequested?.Invoke("Both speakers must be playing before Fix sync can listen.");
            return;
        }
        IsCalibrating = true;
        CalibrationResult = "";
        CalibrationStatus = "Listening to your speakers…";
        CalibrationFraction = 0;
        try
        {
            var progress = new Progress<CalibrationProgress>(p =>
            {
                CalibrationStatus = p.Valid
                    ? $"Listening… run {p.Run} of {p.TotalRuns}: {p.DeltaMs:0} ms apart"
                    : $"Listening… run {p.Run} of {p.TotalRuns}: too quiet";
                CalibrationFraction = p.Run / (double)Math.Max(1, p.TotalRuns);
            });
            var result = await _host.CalibrateAsync(Preset, progress, token).ConfigureAwait(true);
            CalibrationStatus = "Aligned.";
            CalibrationFraction = 1;
            CalibrationResult = $"Laptop is {result.RecommendedLaptopDelayMs:0} ms behind the Bluetooth speaker.";
            ToastRequested?.Invoke("Sync fixed. The speakers are aligned.");
        }
        catch (OperationCanceledException)
        {
            CalibrationStatus = "Cancelled.";
        }
        catch (Exception ex)
        {
            CalibrationStatus = "Could not fix sync.";
            CalibrationResult = ex.Message + " Keep the room quiet, then try again.";
        }
        finally
        {
            IsCalibrating = false;
            RefreshAll();
        }
    }

    public async Task<double> MeasureAvLagAsync(CancellationToken token = default)
    {
        if (IsCalibrating) throw new InvalidOperationException("An audio measurement is already running.");
        if (_host.IsLiteMode)
            throw new InvalidOperationException("The A/V audio measurement is unavailable with direct Windows playback because Windows plays directly to the secondary output and DualWave cannot inject a test signal into that path.");
        if (!_host.BothRunning) throw new InvalidOperationException("Connect both speakers before running the A/V sync test.");
        IsCalibrating = true;
        CalibrationResult = "";
        CalibrationStatus = "Measuring audio route delay…";
        CalibrationFraction = 0;
        try
        {
            var progress = new Progress<CalibrationProgress>(p =>
            {
                CalibrationStatus = p.Valid
                    ? $"A/V test… run {p.Run} of {p.TotalRuns}: audio arrived at {Math.Max(p.LaptopMs, p.BluetoothMs):0} ms"
                    : $"A/V test… run {p.Run} of {p.TotalRuns}: too quiet";
                CalibrationFraction = p.Run / (double)Math.Max(1, p.TotalRuns);
            });
            var measured = await _host.MeasureAvLagAsync(Preset, progress, token).ConfigureAwait(true);
            CalibrationStatus = "Measurement complete.";
            CalibrationFraction = 1;
            CalibrationResult = $"Audio route delay measured at {Math.Round(measured, MidpointRounding.AwayFromZero):0} ms using the laptop microphone.";
            ToastRequested?.Invoke("A/V sync test complete. The measured audio delay is saved.");
            return measured;
        }
        catch (OperationCanceledException)
        {
            CalibrationStatus = "Cancelled.";
            throw;
        }
        catch (Exception ex)
        {
            CalibrationStatus = "Could not measure audio delay.";
            CalibrationResult = ex.Message + " Keep the room quiet, then try again.";
            throw;
        }
        finally
        {
            IsCalibrating = false;
            RefreshAll();
        }
    }

    public async Task PlayTestToneAsync(int index)
    {
        try
        {
            await _host.PlayTestToneAsync(index, CancellationToken.None).ConfigureAwait(true);
            ToastRequested?.Invoke($"Test sound played on {(index == 0 ? LaptopName : BluetoothName)}.");
        }
        catch (Exception ex) { ToastRequested?.Invoke(ex.Message); }
    }

    public async Task<bool> ReconnectNowAsync()
    {
        try
        {
            await _host.ReconnectBluetoothAsync().ConfigureAwait(true);
            RefreshAll();
            if (_host.BluetoothRunning)
            {
                ToastRequested?.Invoke($"{BluetoothName} is connected.");
                return true;
            }
            ToastRequested?.Invoke("Reconnect the output in Windows Sound settings and try again.");
            return false;
        }
        catch (Exception ex) { ToastRequested?.Invoke(ex.Message); return false; }
    }

    public async Task TogglePauseAsync()
    {
        var pause = !_host.IsPaused;
        try
        {
            await _host.SetPausedAsync(pause).ConfigureAwait(true);
            ToastRequested?.Invoke(pause ? "DualWave paused. Windows is using your normal speakers." : "DualWave resumed.");
        }
        catch (Exception ex) { ToastRequested?.Invoke(ex.Message); }
        RefreshAll();
    }

    public void OpenBluetoothSettings()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); }
        catch { }
    }

    public async Task<(bool Ok, string Message)> SmokeTestAsync(AudioEndpoint endpoint, CancellationToken token)
    {
        var result = await _host.SmokeTestAsync(endpoint, token).ConfigureAwait(true);
        return (result.Ok, result.Message);
    }

    public void ApplyEndpoint(int index, string id)
    {
        if (index == 0) _host.SetLaptopEndpoint(id);
        else _host.SetBluetoothEndpoint(id);
    }

    public DeviceDisplay GetEndpointDisplay(AudioEndpoint endpoint) => _host.GetEndpointDisplay(endpoint);

    public void RenameDevice(int index, string name)
    {
        _host.RenameDevice(index, name);
        RefreshAll();
    }

    public void OpenFullModeDownload()
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://vb-audio.com/Cable/") { UseShellExecute = true }); }
        catch { }
    }

    private void OnBluetoothSwitchOffered(string endpointId, string displayName)
    {
        void Offer() => ActionToastRequested?.Invoke($"Switch to {displayName}?", "Switch", () =>
        {
            ApplyEndpoint(1, endpointId);
            return Task.CompletedTask;
        });
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) Offer();
        else dispatcher.BeginInvoke(Offer);
    }

    public void MarkSetupComplete()
    {
        _host.MarkWizardCompleted();
        RefreshAll();
    }

    public void OpenLogs()
    {
        var path = DualWave.Core.Settings.ProductPaths.DataDirectory;
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true }); }
        catch { }
    }

    public void ResetAll()
    {
        _host.ResetSettings();
        RefreshAll();
        ToastRequested?.Invoke("Settings were reset to defaults.");
    }

    public void RequestSetup() => SetupRequested?.Invoke();

    private void OnHostChanged()
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess()) RefreshAll();
        else dispatcher.BeginInvoke(RefreshAll);
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (++_tick % 8 == 0) RefreshAll();
        if (!_host.IsInitialized) return;
        try
        {
            var laptop = _host.ReadMeter(0);
            var bluetooth = _host.ReadMeter(1);
            var lt = Math.Clamp(laptop.Rms * 2.6, 0, 1);
            var bt = Math.Clamp(bluetooth.Rms * 2.6, 0, 1);
            LaptopLevel = _laptopLevel + (lt - _laptopLevel) * 0.35;
            BluetoothLevel = _bluetoothLevel + (bt - _bluetoothLevel) * 0.35;
            LaptopPeak = Math.Clamp(laptop.Peak * 1.4, 0, 1);
            BluetoothPeak = Math.Clamp(bluetooth.Peak * 1.4, 0, 1);
        }
        catch { }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _timer.Stop();
        _host.Changed -= OnHostChanged;
        _host.BluetoothSwitchOffered -= OnBluetoothSwitchOffered;
    }
}
