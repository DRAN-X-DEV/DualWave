using System.Diagnostics;
using System.IO;
using DualWave.App.Themes;
using DualWave.Core.Abstractions;
using DualWave.Core.Dsp;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Core.Sync;
using DualWave.Windows;
using DualWave.Windows.Calibration;
using DualWave.Windows.Capture;
using DualWave.Windows.Lifecycle;
using DualWave.Windows.Wasapi;
using NAudio.CoreAudioApi;

namespace DualWave.App.Services;

public sealed class RealAudioHost : AudioHostBase
{
    private readonly string _settingsPath;
    private readonly string _tuningPath;
    private readonly EndpointCatalog _catalog = new();
    private readonly DefaultDeviceService _defaults = new();
    private readonly DefaultDeviceRecovery _lifecycle;
    private readonly AutostartRegistration _autostart = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Timer _saveTimer;
    private readonly Timer _volumeTimer;
    private readonly Timer _deviceTimer;
    private readonly object _saveLock = new();
    private readonly SemaphoreSlim _toneGate = new(1, 1);
    private SettingsStore _settingsStore = null!;
    private TuningStore? _tuningStore;
    private WindowsAudioEngine? _engine;
    private VolumeSync? _volume;
    private EndpointNotifications? _notifications;
    private ControlActor? _actor;
    private DefaultDeviceWatchdog? _watchdog;
    private BluetoothMonitor? _bluetoothMonitor;
    private string? _monitorEndpoint;
    private AudioEndpoint? _cable;
    private AudioEndpoint? _laptop;
    private AudioEndpoint? _bluetooth;
    private IReadOnlyList<AudioEndpoint> _renderEndpoints = [];
    private IReadOnlyDictionary<string, DeviceFacts> _endpointFacts = new Dictionary<string, DeviceFacts>(StringComparer.OrdinalIgnoreCase);
    private bool _liteMode = true;
    private bool _ownsDefault;
    private string? _ownedDefaultId;
    private int _latencyRequest;
    private bool _initialized;
    private string? _error;
    private string? _btError;
    private int _btPollBusy;
    private string _lastDeviceSignature = "";
    private HashSet<string> _knownBluetoothIds = new(StringComparer.OrdinalIgnoreCase);
    private int _disposed;

    public RealAudioHost()
    {
        var root = DualWave.Core.Settings.ProductPaths.DataDirectory;
        Directory.CreateDirectory(root);
        _settingsPath = Path.Combine(root, "settings.json");
        _tuningPath = Path.Combine(root, "tuning.json");
        _lifecycle = new DefaultDeviceRecovery(_defaults, root);
        _settingsStore = new SettingsStore(_settingsPath);
        CurrentSettings = _settingsStore.Load();
        if (!File.Exists(_tuningPath))
        {
            var seed = Path.Combine(AppContext.BaseDirectory, "tuning.default.json");
            if (File.Exists(seed)) File.Copy(seed, _tuningPath);
        }
        _saveTimer = new Timer(_ => SaveNow(), null, Timeout.Infinite, Timeout.Infinite);
        _volumeTimer = new Timer(_ => PollVolume(), null, Timeout.Infinite, Timeout.Infinite);
        _deviceTimer = new Timer(_ => PollDevices(), null, 1000, 1000);
    }

    public override bool IsInitialized => _initialized;
    public override bool IsLiteMode => _engine is null ? CurrentSettings.ForceLiteMode || _cable is null : _liteMode;
    public override string CaptureModeName => IsLiteMode ? "Lite" : "Full";
    public override string? Error => _error;
    public override string LaptopDeviceName => _laptop?.Name ?? "Primary output";
    public override string BluetoothDeviceName => _bluetooth?.Name ?? "Bluetooth speaker";
    public override string? BluetoothId => _bluetooth?.Id;
    public override bool LaptopRunning => DiagnosticsOrEmpty().ElementAtOrDefault(0)?.State == "Running";
    public override bool BluetoothRunning => DiagnosticsOrEmpty().ElementAtOrDefault(1)?.State == "Running";
    public override bool BluetoothReconnecting
    {
        get
        {
            if (IsPaused || !BluetoothEndpointPresent) return false;
            var diag = DiagnosticsOrEmpty().ElementAtOrDefault(1);
            return diag is null ? string.IsNullOrWhiteSpace(_error) : diag.State != "Running";
        }
    }
    public override string? BluetoothError => _btError;
    public override bool BluetoothEndpointPresent =>
        _bluetooth is { IsActive: true };
    public override int? BluetoothBatteryPercent => _bluetoothMonitor?.BatteryPercent;
    public override string BluetoothMonitorStatus => _bluetoothMonitor?.StatusText ?? "Status unavailable";
    public override IReadOnlyList<AudioEndpoint> RenderEndpoints => _renderEndpoints;
    public override AudioEndpoint? CableEndpoint => _cable;

    public override DeviceDisplay GetDeviceDisplay(int index)
    {
        EnsureOutputs();
        var output = CurrentSettings.Outputs[index];
        var endpoint = index == 0 ? _laptop : _bluetooth;
        var value = endpoint ?? new AudioEndpoint(output.EndpointId,
            index == 0 ? "Built-in speakers" : "Bluetooth speaker",
            index == 0 ? EndpointKind.LaptopSpeaker : EndpointKind.Bluetooth,
            new AudioFormat(48_000, 2), false);
        CurrentSettings.DeviceNames.TryGetValue(value.Id, out var customName);
        _endpointFacts.TryGetValue(value.Id, out var facts);
        var running = index == 0 ? LaptopRunning : BluetoothRunning;
        var connected = _renderEndpoints.Any(x => x.Id.Equals(value.Id, StringComparison.OrdinalIgnoreCase));
        facts = (facts ?? new DeviceFacts()) with
        {
            HasBattery = index == 0 ? ReadBatteryPresent() : null,
            IsRunning = running,
            IsConnected = connected,
            Status = IsPaused ? "Paused" : !connected ? "Output disconnected" :
                running ? "Connected" : index == 1 ? "Reconnecting…" : "Off"
        };
        return DeviceDisplayInfo.Describe(value, facts, customName);
    }

    public override DeviceDisplay GetEndpointDisplay(AudioEndpoint endpoint)
    {
        CurrentSettings.DeviceNames.TryGetValue(endpoint.Id, out var customName);
        _endpointFacts.TryGetValue(endpoint.Id, out var facts);
        return DeviceDisplayInfo.Describe(endpoint, facts, customName);
    }

    public override MeterValues ReadMeter(int path) => _engine?.Meters.Read(path) ?? new MeterValues();
    public override EngineParams Plan => _engine?.CurrentPlan
        ?? RoutingPlan.Compute(BuildRoutingConfig(), LaptopRunning, BluetoothRunning);
    public override double EstimateAvLagMs() => _engine?.EstimateAvLagMs() ?? 0;

    public override string DiagnosticsText
    {
        get
        {
            if (IsPaused) return "DualWave is paused. Windows is using your normal speakers.";
            if (_engine is null) return _error ?? "Audio engine is not running.";
            var lines = _engine.GetDiagnostics().Select(x =>
                $"{x.Endpoint}: {x.State}; FIFO {x.FifoFillMs:F1} ms; drift {x.DriftPpm:F0} ppm; xruns {x.Xruns}; " +
                $"resyncs {x.Resyncs}; reconnects {x.Reconnects}; strategy S{x.Strategy}" +
                (string.IsNullOrWhiteSpace(x.LastError) ? "" : $"; error {x.LastError}"));
            return string.Join(Environment.NewLine, lines) + $"{Environment.NewLine}Capture gaps: {_engine.CaptureGaps}";
        }
    }

    public override async Task InitializeAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_initialized) return;
            ProcessHardening.Apply();
            _settingsStore = new SettingsStore(_settingsPath);
            _tuningStore = new TuningStore(_tuningPath);
            _tuningStore.Reloaded += tuning =>
            {
                CurrentTuning = tuning;
                RebuildPlan();
                RaiseChanged();
            };
            _tuningStore.ReloadError += ex => _btError = $"Tuning reload failed: {ex.Message}";
            CurrentTuning = _tuningStore.Current;
            ThemeManager.Apply(CurrentSettings.Appearance);
            ReconcileAutostart();
            await BuildAsync(first: true).ConfigureAwait(false);
            _initialized = true;
        }
        finally { _gate.Release(); }
    }

    public override Task RestartAsync() => RestartCoreAsync();

    protected override void OnLatencyProfileChanged()
    {
        var request = Interlocked.Increment(ref _latencyRequest);
        _ = Task.Run(async () =>
        {
            await Task.Delay(120).ConfigureAwait(false);
            if (Volatile.Read(ref _disposed) == 0 && request == Volatile.Read(ref _latencyRequest))
                await RestartCoreAsync(request).ConfigureAwait(false);
        });
    }

    private async Task RestartCoreAsync(int? latencyRequest = null, WindowsAudioEngine? invalidatedEngine = null)
    {
        try { await _gate.WaitAsync().ConfigureAwait(false); }
        catch (ObjectDisposedException) { return; }
        try
        {
            if (!_initialized || IsPaused || Volatile.Read(ref _disposed) != 0 ||
                (invalidatedEngine is not null && !ReferenceEquals(invalidatedEngine, _engine)) ||
                (latencyRequest is int request && request != Volatile.Read(ref _latencyRequest))) return;
            TeardownEngine();
            await BuildAsync(first: false, preserveMatchingDefault: latencyRequest.HasValue || invalidatedEngine is not null).ConfigureAwait(false);
        }
        finally { _gate.Release(); }
    }

    private async Task BuildAsync(bool first, bool preserveMatchingDefault = false)
    {
        _error = null;
        if (!preserveMatchingDefault && !RestoreOwnedDefault()) { RaiseChanged(); return; }
        try
        {
            IReadOnlyDictionary<string, DeviceFacts> discoveredFacts = new Dictionary<string, DeviceFacts>(StringComparer.OrdinalIgnoreCase);
            _renderEndpoints = await Task.Run(() => _catalog.GetRenderEndpoints(out discoveredFacts)).ConfigureAwait(false);
            _endpointFacts = discoveredFacts;
            _cable = FindEndpoint(_renderEndpoints, x => x.Kind == EndpointKind.VirtualCable && x.IsActive);
            if (_knownBluetoothIds.Count == 0)
                _knownBluetoothIds = new HashSet<string>(_renderEndpoints.Where(x => x.Kind == EndpointKind.Bluetooth && x.IsActive)
                    .Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
            ResolveOutputs();
            EnsureOutputs();

            // Full mode is used when a cable already exists. Lite is the no-download default and
            // can always be forced, even while the cable remains installed.
            var useLite = CurrentSettings.ForceLiteMode || _cable is null;
            _liteMode = useLite;
            if (useLite && CurrentSettings.MeasuredAvLagMs is not null)
            {
                CurrentSettings.MeasuredAvLagMs = null;
                ScheduleSave();
            }
            var laptop = _laptop!.Value;
            var bluetooth = _bluetooth!.Value;
            if (string.IsNullOrWhiteSpace(laptop.Id))
            {
                _error = "No primary playback output was found. Connect an output, then tap Re-check devices.";
                RaiseChanged();
                return;
            }
            if (useLite && (!bluetooth.IsActive || string.IsNullOrWhiteSpace(bluetooth.Id)))
            {
                if (!RestoreOwnedDefault()) { RaiseChanged(); return; }
                _error = "Connect two playback outputs in Windows, then choose them in Settings.";
                RaiseChanged();
                return;
            }
            if (useLite && !PresetLibrary.IsAvailableInLiteMode(CurrentSettings.Preset))
            {
                // Night and Bass change the Bluetooth feed, which Lite mode never renders.
                CurrentSettings.Preset = "Balanced";
                ScheduleSave();
            }

            var latencyMs = CurrentTuning.LatencyProfiles.TryGetValue(CurrentSettings.LatencyProfile, out var profile)
                ? profile.BufferMs : 50;
            var routing = BuildRoutingConfig();
            var cached = new[] { CurrentSettings.Outputs[0].Strategy, CurrentSettings.Outputs[1].Strategy };
            var captureEndpoint = useLite ? bluetooth : _cable!.Value;
            var defaultTarget = useLite ? bluetooth : (CurrentSettings.KeepCableAsDefault ? captureEndpoint : (AudioEndpoint?)null);
            var preserveDefault = preserveMatchingDefault && _ownsDefault && defaultTarget is { } sameTarget &&
                string.Equals(_ownedDefaultId, sameTarget.Id, StringComparison.OrdinalIgnoreCase);
            if (!preserveDefault && !RestoreOwnedDefault()) { RaiseChanged(); return; }
            var renderBluetooth = useLite
                ? bluetooth with { Id = bluetooth.Id + "|null", Name = bluetooth.Name + " (Windows native)" }
                : bluetooth;
            var rendererFactory = useLite
                ? new LiteRendererFactory(RendererFactory.Create(CurrentTuning))
                : RendererFactory.Create(CurrentTuning);
            var engine = await Task.Run(() => new WindowsAudioEngine(
                captureEndpoint, [laptop, renderBluetooth], routing,
                rendererFactory: rendererFactory,
                cachedStrategies: cached,
                latencyMs: latencyMs,
                smokeTestSeconds: preserveDefault ? 0 : CurrentTuning.SmokeTestSeconds,
                openRetries: CurrentTuning.OpenRetries,
                retryWaitMs: CurrentTuning.RetryWaitMs,
                onStrategy: CacheStrategy,
                capture: useLite ? new WasapiLoopbackSource(bluetooth.Id) : null,
                keepAlive: null,
                enableNotifications: true)).ConfigureAwait(false);
            _engine = engine;
            _engine.Start();

            try { _volume = new VolumeSync(captureEndpoint.Id); _volumeTimer.Change(250, 250); }
            catch (Exception ex) { _btError = $"Endpoint volume unavailable: {ex.Message}"; }
            if (bluetooth.IsActive && bluetooth.Kind == EndpointKind.Bluetooth) StartBluetoothMonitor(bluetooth);

            if (defaultTarget is { } target)
            {
                if (preserveDefault)
                    TryStartWatchdog(target.Id);
                else if (!_lifecycle.SnapshotAndLock(target.Id, out var lockError))
                    _error = $"DualWave could not save your normal audio device: {lockError}";
                else if (!_defaults.SetDefault(target.Id, out var switchError))
                    _error = $"Windows did not accept {target.Name} as the default device: {switchError}";
                else
                {
                    _ownsDefault = true;
                    _ownedDefaultId = target.Id;
                    TryStartWatchdog(target.Id);
                }
            }
            else
            {
                _lifecycle.RestoreAndUnlock(out _);
            }

            RaiseChanged();
        }
        catch (Exception ex)
        {
            _error = ex.Message;
            _engine?.Dispose();
            _engine = null;
            RaiseChanged();
        }
    }

    private bool RestoreOwnedDefault()
    {
        if (_ownsDefault && !_lifecycle.RestoreAndUnlock(out _error)) return false;
        _ownsDefault = false;
        _ownedDefaultId = null;
        return true;
    }

    private void StartBluetoothMonitor(AudioEndpoint bluetooth)
    {
        _bluetoothMonitor?.Dispose();
        _bluetoothMonitor = null;
        _monitorEndpoint = null;
        if (string.IsNullOrWhiteSpace(bluetooth.Id)) return;
        var monitor = new BluetoothMonitor(bluetooth.Id);
        monitor.Changed += () => RaiseChanged();
        _bluetoothMonitor = monitor;
        _monitorEndpoint = bluetooth.Id;
        _ = monitor.StartAsync();
    }

    /// <summary>Refreshes live names/statuses within one second and offers newly connected speakers.</summary>
    private void PollDevices()
    {
        if (Volatile.Read(ref _disposed) != 0 || IsPaused || !_initialized) return;
        if (Interlocked.CompareExchange(ref _btPollBusy, 1, 0) != 0) return;
        try
        {
            if (!_gate.Wait(0)) return;
            try
            {
                var active = _catalog.GetActiveRenderEndpoints(out var facts);
                var defaults = _defaults.GetDefaults();
                var signature = string.Join("|", active.OrderBy(x => x.Id)
                    .Select(x => $"{x.Id}:{x.Name}:{x.IsActive}")) + $"|default:{defaults.Multimedia}";
                var changed = !string.Equals(signature, _lastDeviceSignature, StringComparison.Ordinal);
                _lastDeviceSignature = signature;
                _renderEndpoints = active;
                _endpointFacts = facts;
                _cable = FindEndpoint(active, x => x.Kind == EndpointKind.VirtualCable && x.IsActive);

                var bluetooth = active.Where(x => DeviceSelection.IsBluetoothOutput(x)).ToArray();
                var selectedId = CurrentSettings.Outputs[1].EndpointId;
                var wasActive = _bluetooth is { IsActive: true };
                var selected = FindEndpoint(active, x => x.Id.Equals(selectedId, StringComparison.OrdinalIgnoreCase));
                if (selected is { } current)
                {
                    _bluetooth = current;
                    if (current.Kind == EndpointKind.Bluetooth && !string.Equals(_monitorEndpoint, current.Id, StringComparison.OrdinalIgnoreCase)) StartBluetoothMonitor(current);
                }
                else if (!string.IsNullOrWhiteSpace(selectedId))
                {
                    _bluetooth = (_bluetooth ?? new AudioEndpoint(selectedId, "Bluetooth speaker", EndpointKind.Bluetooth,
                        new AudioFormat(48_000, 2), false)) with
                    { IsActive = false };
                }

                var known = new HashSet<string>(bluetooth.Select(x => x.Id), StringComparer.OrdinalIgnoreCase);
                var added = DeviceSelection.FindNewBluetooth(bluetooth.Where(x => x.Id != _laptop?.Id).ToArray(), selectedId, _knownBluetoothIds);
                if (added is not null)
                {
                    var display = GetEndpointDisplay(added.Value);
                    OfferBluetoothSwitch(added.Value.Id, display.DisplayName);
                }
                _knownBluetoothIds = known;

                if (_engine is { CaptureInvalidated: true } invalidatedEngine)
                    _ = RestartCoreAsync(invalidatedEngine: invalidatedEngine);
                else if (changed && (_engine is null || string.IsNullOrWhiteSpace(selectedId)
                    || (_liteMode && wasActive != (selected is not null))))
                    _ = RestartAsync();
                if (changed) RaiseChanged();
            }
            finally { _gate.Release(); }
        }
        catch { /* Enumeration failures must never affect playback. */ }
        finally { Volatile.Write(ref _btPollBusy, 0); }
    }

    private void ResolveOutputs()
    {
        EnsureOutputs();
        var active = _renderEndpoints
            .Where(x => x.Kind != EndpointKind.VirtualCable && x.IsActive && !string.IsNullOrWhiteSpace(x.Id))
            .ToArray();

        var savedLaptop = CurrentSettings.Outputs[0].EndpointId;
        var savedBluetooth = CurrentSettings.Outputs[1].EndpointId;
        var pair = DeviceSelection.ChooseTwoOutputs(active, savedLaptop, savedBluetooth);
        _laptop = pair.First ?? new AudioEndpoint(savedLaptop, "Primary output", EndpointKind.Other, new AudioFormat(48_000, 2), false);
        _bluetooth = pair.Second ?? new AudioEndpoint(string.Equals(savedBluetooth, savedLaptop, StringComparison.OrdinalIgnoreCase) ? "" : savedBluetooth,
            "Secondary output", EndpointKind.Other, new AudioFormat(48_000, 2), false);

        var laptop = _laptop.Value;
        var bluetooth = _bluetooth.Value;
        if (!string.IsNullOrWhiteSpace(laptop.Id) && laptop.Id != savedLaptop)
            CurrentSettings.Outputs[0] = CurrentSettings.Outputs[0] with { EndpointId = laptop.Id, DeviceType = laptop.Kind.ToString() };
        if (!string.IsNullOrWhiteSpace(bluetooth.Id) && bluetooth.Id != savedBluetooth)
            CurrentSettings.Outputs[1] = CurrentSettings.Outputs[1] with { EndpointId = bluetooth.Id, DeviceType = bluetooth.Kind.ToString() };
        ScheduleSave();
    }

    private void TryStartWatchdog(string cableId)
    {
        try
        {
            _notifications = new EndpointNotifications();
            _actor = new ControlActor();
            _watchdog = new DefaultDeviceWatchdog(cableId, CurrentSettings.KeepCableAsDefault, _defaults, _actor, _notifications);
        }
        catch (Exception) { /* Mica/COM unavailable must never stop playback. */ }
    }

    private void CacheStrategy(int slot, int strategy)
    {
        if ((uint)slot >= CurrentSettings.Outputs.Count) return;
        var endpoint = slot == 0 ? _laptop : _bluetooth;
        if (endpoint is not { } found) return;
        var current = CurrentSettings.Outputs[slot];
        if (current.Strategy == strategy && current.EndpointId == found.Id) return;
        CurrentSettings.Outputs[slot] = current with { EndpointId = found.Id, Strategy = strategy };
        ScheduleSave();
    }

    public override void RefreshDevices()
    {
        try
        {
            var hadNoEngine = _engine is null;
            EndpointCatalog.InvalidateCache();
            _renderEndpoints = _catalog.GetRenderEndpoints(out var facts);
            _endpointFacts = facts;
            _cable = FindEndpoint(_renderEndpoints, x => x.Kind == EndpointKind.VirtualCable && x.IsActive) ?? _cable;
            var hasPair = _renderEndpoints.Count(DeviceSelection.IsSelectable) >= 2;
            RaiseChanged();
            // A newly available capture source or Bluetooth speaker retries an idle host automatically.
            if (hadNoEngine && (_cable is not null || hasPair)) _ = RestartAsync();
        }
        catch (Exception ex) { _error = ex.Message; RaiseChanged(); }
    }

    public override void SetBluetoothEndpoint(string endpointId) => SelectOutput(1, endpointId);
    public override void SetLaptopEndpoint(string endpointId) => SelectOutput(0, endpointId);

    private void SelectOutput(int index, string endpointId)
    {
        EnsureOutputs();
        var selected = FindEndpoint(_renderEndpoints, x => DeviceSelection.IsSelectable(x) &&
            x.Id.Equals(endpointId, StringComparison.OrdinalIgnoreCase));
        if (selected is null) return;
        var current = CurrentSettings.Outputs[index];
        if (endpointId.Equals(current.EndpointId, StringComparison.OrdinalIgnoreCase)) return;
        var other = CurrentSettings.Outputs[1 - index];
        if (endpointId.Equals(other.EndpointId, StringComparison.OrdinalIgnoreCase))
            CurrentSettings.Outputs[1 - index] = other with { EndpointId = current.EndpointId, Strategy = null, MeasuredLatencyMs = null, TrimMs = 0 };
        CurrentSettings.Outputs[index] = current with { EndpointId = endpointId, Strategy = null, MeasuredLatencyMs = null, TrimMs = 0 };
        CurrentSettings.MeasuredAvLagMs = null;
        OnSettingsChanged();
        _ = RestartAsync();
    }

    private RoutingConfig BuildRoutingConfig()
    {
        var routing = RoutingConfig.FromSettings(CurrentSettings, CurrentTuning);
        return routing with
        {
            DefaultFrontDelayMs = _bluetooth?.Kind == EndpointKind.Bluetooth ? routing.DefaultFrontDelayMs : 0,
            MasterVolumePct = 100,
            MasterMute = false,
            LoudnessDb = 0,
            StereoWidthPct = 0,
            LoopbackFollowsEndpointVolume = !_liteMode,
            Laptop = routing.GetOutput(0) with { VolumePct = 100, Mute = SoloSlot == 1 },
            Bluetooth = routing.GetOutput(1) with { VolumePct = 100, Mute = SoloSlot == 0 }
        };
    }

    protected override void RebuildPlan()
    {
        if (_engine is null) return;
        try { _engine.UpdateRouting(BuildRoutingConfig() with { Bypass = IsBypassed }); }
        catch (Exception ex) { _error = ex.Message; }
    }

    protected override void ScheduleSave() => _saveTimer.Change(450, Timeout.Infinite);

    public override void SaveSettings()
    {
        _saveTimer.Change(Timeout.Infinite, Timeout.Infinite);
        SaveNow();
    }

    private void SaveNow()
    {
        try
        {
            lock (_saveLock)
            {
                if (_settingsStore is null) return;
                _settingsStore.Save(CurrentSettings);
            }
        }
        catch (Exception ex) { _error = $"Could not save settings: {ex.Message}"; }
    }

    private void PollVolume()
    {
        try
        {
            if (_volume is null || _engine is null) return;
            _engine.SetCaptureVolume(_volume.Volume, _volume.Muted);
        }
        catch (Exception) { }
    }

    public override async Task SetPausedAsync(bool paused)
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (IsPaused == paused) return;
            if (paused)
            {
                IsPaused = true;
                TeardownEngine();
                if (_ownsDefault || _lifecycle.HasPendingRecovery) _lifecycle.RestoreAndUnlock(out _);
                _ownsDefault = false;
            }
            else
            {
                IsPaused = false;
                await BuildAsync(first: false).ConfigureAwait(false);
            }
        }
        finally { _gate.Release(); }
        RaiseChanged();
    }

    public override async Task<bool> ReconnectBluetoothAsync()
    {
        if (IsPaused) return false;
        var monitor = _bluetoothMonitor;
        var triggered = monitor is not null && await monitor.TryTriggerConnectionAsync().ConfigureAwait(false);
        await RestartAsync().ConfigureAwait(false);
        return triggered || BluetoothRunning;
    }

    public override void SetKeepCableAsDefault(bool value)
    {
        CurrentSettings.KeepCableAsDefault = value;
        OnSettingsChanged();
        if (value)
        {
            _ = ApplyDefaultsAsync();
            return;
        }

        _watchdog?.Dispose();
        _watchdog = null;
        _lifecycle.RestoreAndUnlock(out var error);
        if (!string.IsNullOrWhiteSpace(error)) _btError = $"Could not restore your normal audio device: {error}";
        RaiseChanged();
    }

    public override async Task<(bool Ok, string Message)> ApplyDefaultsAsync()
    {
        if (_cable is null) return (false, "No virtual cable is available.");
        try
        {
            var cable = _cable.Value;
            if (!_lifecycle.SnapshotAndLock(cable.Id, out var lockError))
                return (false, $"DualWave could not save your normal audio device: {lockError}");
            var ok = await Task.Run(() => _defaults.SetDefault(cable.Id, out var error)).ConfigureAwait(false);
            return ok ? (true, "Windows is sending audio through DualWave.") : (false, "Windows did not accept the virtual cable as the default device.");
        }
        catch (Exception ex) { return (false, ex.Message); }
    }

    public override async Task<CalibrationResult> CalibrateAsync(string preset, IProgress<CalibrationProgress>? progress, CancellationToken token)
    {
        if (_liteMode)
            throw new InvalidOperationException("Automatic sync calibration is unavailable with direct Windows playback because Windows plays directly to the secondary output and DualWave cannot send a test burst to that speaker.");
        var engine = _engine ?? throw new InvalidOperationException("Audio is not running yet.");
        if (!engine.SupportsAcousticCalibration)
            throw new InvalidOperationException("Calibration requires both physical speaker outputs to be active.");
        if (!engine.BothRunning) throw new InvalidOperationException("Both outputs must be running before calibration.");
        var result = await Task.Run(async () =>
        {
            var runner = new CalibrationRunner(engine);
            return await runner.RunAsync(CurrentTuning, preset, CurrentSettings.SurroundIntensityPct, progress, token).ConfigureAwait(false);
        }, token).ConfigureAwait(false);
        CalibrationSettings.Apply(CurrentSettings, result);
        SaveSettings();
        RebuildPlan();
        RaiseChanged();
        return result;
    }

    public override async Task<double> MeasureAvLagAsync(string preset, IProgress<CalibrationProgress>? progress, CancellationToken token)
    {
        if (_liteMode)
            throw new InvalidOperationException("The A/V audio measurement is unavailable with direct Windows playback because Windows plays directly to the secondary output and DualWave cannot inject a test signal into that path.");
        var engine = _engine ?? throw new InvalidOperationException("Audio is not running yet.");
        if (!engine.SupportsAcousticCalibration)
            throw new InvalidOperationException("The A/V audio measurement requires both physical speaker outputs to be active.");
        if (!engine.BothRunning) throw new InvalidOperationException("Both speakers must be connected to measure audio delay.");
        var result = await Task.Run(async () =>
        {
            var runner = new CalibrationRunner(engine);
            return await runner.RunAsync(CurrentTuning, preset, CurrentSettings.SurroundIntensityPct, progress, token).ConfigureAwait(false);
        }, token).ConfigureAwait(false);
        CalibrationSettings.Apply(CurrentSettings, result);
        SaveSettings();
        RebuildPlan();
        RaiseChanged();
        return CurrentSettings.MeasuredAvLagMs ?? Math.Max(result.LaptopMs, result.BluetoothMs);
    }

    public override async Task<(double[] GainsDb, string Microphone)> AutoTuneOutputEqAsync(int index, CancellationToken token)
    {
        if (_engine is null) throw new InvalidOperationException("Audio engine is not ready.");
        var result = await new MicrophoneEqCalibrator(_engine).RunAsync(index, token).ConfigureAwait(false);
        SetOutputEq(index, result.GainsDb, enabled: true);
        SaveSettings();
        return result;
    }

    public override async Task<(bool Ok, string Message, RenderStrategy? Strategy)> SmokeTestAsync(AudioEndpoint endpoint, CancellationToken token)
    {
        try
        {
            return await Task.Run(() =>
            {
                var chain = new RenderStrategyChain(RendererFactory.Create(CurrentTuning), CurrentTuning.OpenRetries, CurrentTuning.RetryWaitMs);
                var cached = CurrentSettings.Outputs.FirstOrDefault(x => x.EndpointId == endpoint.Id)?.Strategy;
                var result = chain.Open(endpoint, cached, 50, 1);
                result.Renderer.Dispose();
                return (true, $"Sound check passed with S{(int)result.Strategy}.", (RenderStrategy?)result.Strategy);
            }, token).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return (false, $"Sound check failed: {ex.Message}", null);
        }
    }

    public override async Task PlayTestToneAsync(int outputIndex, CancellationToken token)
    {
        var engine = _engine ?? throw new InvalidOperationException("Audio is not running yet.");
        if (!await _toneGate.WaitAsync(0, token).ConfigureAwait(false))
            throw new InvalidOperationException("Another test sound is already playing.");
        try
        {
            var rate = engine.SampleRate;
            var samples = rate;
            var tone = new float[samples];
            var fade = rate / 100;
            for (var i = 0; i < samples; i++)
            {
                var envelope = Math.Min(1.0, Math.Min(i, samples - 1 - i) / (double)fade);
                tone[i] = (float)(Math.Sin(2 * Math.PI * 440 * i / rate) * 0.16 * envelope);
            }
            var silence = new float[samples];
            engine.BeginCalibration(outputIndex == 0 ? tone : silence, outputIndex == 1 ? tone : silence);
            try { await Task.Delay(900, token).ConfigureAwait(false); }
            finally { engine.EndCalibration(); }
        }
        finally { _toneGate.Release(); }
    }

    protected override void ApplyStartWithWindows(bool enabled)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            _autostart.Apply(enabled, exe, "--tray");
        }
        catch (Exception) { }
    }

    private void ReconcileAutostart()
    {
        try
        {
            if (!CurrentSettings.StartWithWindows) return;
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe) || _autostart.IsEnabledFor(exe)) return;
            _autostart.Apply(true, exe, "--tray");
        }
        catch (Exception) { }
    }

    private static bool? ReadBatteryPresent()
    {
        try
        {
            var status = new SystemPowerStatus();
            if (!GetSystemPowerStatus(ref status)) return null;
            if (status.BatteryFlag == 255 || (status.BatteryFlag & 128) != 0) return false;
            return true;
        }
        catch { return null; }
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(ref SystemPowerStatus status);

    private static AudioEndpoint? FindEndpoint(IEnumerable<AudioEndpoint> endpoints, Func<AudioEndpoint, bool> predicate)
    {
        foreach (var endpoint in endpoints)
            if (predicate(endpoint)) return endpoint;
        return null;
    }

    private AudioPathDiagnostics[] DiagnosticsOrEmpty()
    {
        try { return _engine?.GetDiagnostics() ?? []; }
        catch { return []; }
    }

    private void TeardownEngine()
    {
        _volumeTimer.Change(Timeout.Infinite, Timeout.Infinite);
        _watchdog?.Dispose(); _watchdog = null;
        _notifications?.Dispose(); _notifications = null;
        _actor?.DisposeAsync().AsTask().GetAwaiter().GetResult(); _actor = null;
        _bluetoothMonitor?.Dispose(); _bluetoothMonitor = null;
        _volume?.Dispose(); _volume = null;
        if (_engine is not null)
        {
            _engine.Dispose();
            _engine = null;
        }
    }

    public override void ResetSettings()
    {
        base.ResetSettings();
        ThemeManager.Apply(CurrentSettings.Appearance);
        _ = RestartAsync();
    }

    public override string CopyDiagnosticsText()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"DualWave diagnostics — {ProductInfo.Version}");
        sb.AppendLine($"OS: {System.Runtime.InteropServices.RuntimeInformation.OSDescription}");
        sb.AppendLine($"Mode: {(_liteMode ? "Windows playback loopback" : "Virtual cable")}");
        sb.AppendLine($"Paused: {IsPaused}  Bypass: {IsBypassed}  Error present: {!string.IsNullOrWhiteSpace(Error)}");
        sb.AppendLine($"Bluetooth present: {BluetoothEndpointPresent}  Running: {BluetoothRunning}  Battery: {BluetoothBatteryPercent ?? -1}%");
        sb.AppendLine($"Cable endpoint present: {_cable is not null}");
        sb.AppendLine($"Laptop endpoint present: {_laptop is not null}");
        sb.AppendLine($"Bluetooth endpoint present: {_bluetooth is not null}");
        sb.AppendLine($"Windows default render set: {!string.IsNullOrWhiteSpace(_defaults.GetDefaults().Console)}");
        sb.AppendLine();
        sb.AppendLine("Render endpoints:");
        for (var i = 0; i < _renderEndpoints.Count; i++)
            sb.AppendLine("  " + DiagnosticsPrivacy.DescribeRenderEndpoint(i, _renderEndpoints[i]));
        sb.AppendLine();
        sb.AppendLine("Path diagnostics:");
        var paths = DiagnosticsOrEmpty();
        for (var i = 0; i < paths.Length; i++)
        {
            var d = paths[i];
            sb.AppendLine($"  Output {i + 1}: {d.State}; FIFO {d.FifoFillMs:F1} ms; drift correction {d.DriftPpm:F0} ppm; ratio {d.ResamplingRatio:F6}; xruns {d.Xruns}; renderer underruns {d.RendererUnderruns}; missing frames {d.MissingFrames}; dropped frames {d.DroppedFrames}; resyncs {d.Resyncs}; reconnects {d.Reconnects}; strategy S{d.Strategy}; error present={!string.IsNullOrWhiteSpace(d.LastError)}");
        }
        sb.AppendLine($"Capture gaps: {_engine?.CaptureGaps ?? 0}");
        sb.AppendLine($"WASAPI capture discontinuities: {_engine?.CaptureDiscontinuities ?? 0}");
        sb.AppendLine();
        sb.AppendLine("Settings:");
        sb.AppendLine($"  Preset={CurrentSettings.Preset} MasterVolume={CurrentSettings.MasterVolumePct}% Loudness={CurrentSettings.LoudnessDb} dB");
        sb.AppendLine($"  LoopbackFollowsEndpointVolume={CurrentSettings.LoopbackFollowsEndpointVolume} KeepCableAsDefault={CurrentSettings.KeepCableAsDefault}");
        sb.AppendLine($"  LatencyProfile={CurrentSettings.LatencyProfile} SurroundIntensity={CurrentSettings.SurroundIntensityPct}%");
        sb.AppendLine($"  Laptop role={CurrentSettings.Outputs.ElementAtOrDefault(0)?.Role ?? "-"} delay={CurrentSettings.Outputs.ElementAtOrDefault(0)?.DelayMs ?? 0} ms");
        sb.AppendLine($"  Bluetooth role={CurrentSettings.Outputs.ElementAtOrDefault(1)?.Role ?? "-"} delay={CurrentSettings.Outputs.ElementAtOrDefault(1)?.DelayMs ?? 0} ms");
        sb.AppendLine();
        sb.AppendLine("Recent raw logs omitted to avoid including device names, identifiers, or file paths.");
        return sb.ToString();
    }

    public override string RunSilenceChecks()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Why is it quiet or silent?");
        var fixes = new System.Collections.Generic.List<string>();

        if (IsPaused)
        {
            sb.AppendLine("- DualWave is paused. Resume playback in the tray popover or Home screen.");
            fixes.Add("Resume");
        }

        if (_engine is null)
        {
            sb.AppendLine("- The audio engine is not running. Start DualWave and pick your speakers.");
            fixes.Add("Start DualWave");
        }

        if (!BothRunning)
        {
            sb.AppendLine($"- Not both outputs running: Speaker A={LaptopRunning}, Bluetooth={BluetoothRunning}.");
            if (BluetoothEndpointPresent && !BluetoothRunning)
                sb.AppendLine("  The Bluetooth speaker may be disconnected or in Hands-Free mode. Reconnect it as Stereo/A2DP.");
            if (_cable is null)
                sb.AppendLine("  No virtual cable found. Install VB-CABLE (Full mode) or switch to Lite mode.");
            fixes.Add("Check outputs");
        }

        if (CurrentSettings.MasterVolumePct == 0 || CurrentSettings.MasterMute)
        {
            sb.AppendLine($"- Master volume is {CurrentSettings.MasterVolumePct}% and mute={CurrentSettings.MasterMute}. Raise the master volume and unmute.");
            fixes.Add("Unmute / raise volume");
        }

        var (console, multimedia) = _defaults.GetDefaults();
        var cableId = _cable?.Id;
        if (cableId is not null && string.Equals(console, cableId, System.StringComparison.OrdinalIgnoreCase))
        {
            sb.AppendLine("- Windows default output is set to the virtual cable (expected in Full mode).");
        }
        else if (_cable is not null)
        {
            sb.AppendLine("- Windows default output is not the virtual cable. Audio may not be captured. Run 'Set default to cable'.");
            fixes.Add("Set default to cable");
        }

        if (fixes.Count == 0)
            sb.AppendLine("- No obvious problem found. Both outputs are running and volumes are up. Try a different preset or run Fix sync.");

        sb.AppendLine();
        sb.AppendLine("One-click fixes available: " + string.Join(", ", fixes));
        return sb.ToString();
    }

    public override void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        SaveSettings();
        TeardownEngine();
        _lifecycle.RestoreAndUnlock(out _);
        _tuningStore?.Dispose();
        _saveTimer.Dispose();
        _volumeTimer.Dispose();
        _deviceTimer.Dispose();
        _gate.Dispose();
        _toneGate.Dispose();
    }
}
