using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Core.Sync;
using DualWave.App.Themes;

namespace DualWave.App.Services;

/// <summary>Settings mutations, routing rebuilds, and theme changes shared by the real and demo hosts.</summary>
public abstract class AudioHostBase : IAudioHost
{
    protected AppSettings CurrentSettings = new();
    protected TuningConfig CurrentTuning = new();

    public AppSettings Settings => CurrentSettings;
    public TuningConfig Tuning => CurrentTuning;
    public virtual bool IsInitialized => true;
    public virtual string? Error => null;
    public event Action? Changed;
    public event Action<string, string>? BluetoothSwitchOffered;
    protected void OfferBluetoothSwitch(string endpointId, string displayName) =>
        BluetoothSwitchOffered?.Invoke(endpointId, displayName);

    public abstract string LaptopDeviceName { get; }
    public abstract string BluetoothDeviceName { get; }
    public abstract string? BluetoothId { get; }
    public abstract bool LaptopRunning { get; }
    public abstract bool BluetoothRunning { get; }
    public abstract bool BluetoothReconnecting { get; }
    public virtual bool BothRunning => LaptopRunning && BluetoothRunning;
    public bool IsPaused { get; protected set; }
    public bool IsBypassed { get; private set; }
    public virtual bool IsLiteMode => CurrentSettings.ForceLiteMode || CableEndpoint is null;
    public virtual string CaptureModeName => IsLiteMode ? "Lite" : "Full";
    public virtual int? BluetoothBatteryPercent => null;
    public virtual string BluetoothMonitorStatus => "Status unavailable";
    public abstract string? BluetoothError { get; }
    public abstract bool BluetoothEndpointPresent { get; }
    public abstract MeterValues ReadMeter(int path);
    public abstract EngineParams Plan { get; }
    public abstract double EstimateAvLagMs();
    public abstract string DiagnosticsText { get; }
    public virtual IReadOnlyList<AudioEndpoint> RenderEndpoints => [];
    public virtual AudioEndpoint? CableEndpoint => null;

    public abstract Task InitializeAsync();
    public virtual Task RestartAsync() => Task.CompletedTask;
    public virtual Task SetPausedAsync(bool paused)
    {
        IsPaused = paused;
        RaiseChanged();
        return Task.CompletedTask;
    }
    public virtual Task<bool> ReconnectBluetoothAsync() => Task.FromResult(false);
    public virtual void RefreshDevices() { }
    public abstract Task<CalibrationResult> CalibrateAsync(string preset, IProgress<CalibrationProgress>? progress, CancellationToken token);
    public virtual async Task<double> MeasureAvLagAsync(string preset, IProgress<CalibrationProgress>? progress, CancellationToken token)
    {
        var result = await CalibrateAsync(preset, progress, token).ConfigureAwait(false);
        return Math.Max(result.LaptopMs, result.BluetoothMs);
    }
    public abstract Task<(bool Ok, string Message, RenderStrategy? Strategy)> SmokeTestAsync(AudioEndpoint endpoint, CancellationToken token);
    public abstract Task PlayTestToneAsync(int outputIndex, CancellationToken token);
    public virtual Task<(bool Ok, string Message)> ApplyDefaultsAsync() => Task.FromResult((true, "Default device is already set."));

    /// <summary>Full diagnostics report suitable for copying to a clipboard or GitHub issue.</summary>
    public virtual string CopyDiagnosticsText() => DiagnosticsText;

    /// <summary>Plain-language "why is it silent?" checks with suggested fixes.</summary>
    public virtual string RunSilenceChecks() =>
        "Silence checks:\n- No audio engine is running.\nStart DualWave and pick your speakers, then press Fix sync.";

    public void SetMasterVolume(double percent)
    {
        CurrentSettings.MasterVolumePct = Math.Clamp(percent, 0, 100);
        OnSettingsChanged();
    }

    public void SetLoudness(double decibels)
    {
        CurrentSettings.LoudnessDb = Math.Clamp(decibels, 0, 9);
        OnSettingsChanged();
    }

    public void SetMasterMute(bool mute)
    {
        CurrentSettings.MasterMute = mute;
        OnSettingsChanged();
    }

    public void SetPreset(string preset)
    {
        CurrentSettings.Preset = preset;
        OnSettingsChanged();
    }

    public virtual void SetForceLiteMode(bool value)
    {
        if (CurrentSettings.ForceLiteMode == value) return;
        CurrentSettings.ForceLiteMode = value;
        OnSettingsChanged();
        _ = RestartAsync();
    }

    public virtual void RenameDevice(int index, string name)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        var endpointId = CurrentSettings.Outputs[index].EndpointId;
        if (string.IsNullOrWhiteSpace(endpointId)) return;
        if (string.IsNullOrWhiteSpace(name)) CurrentSettings.DeviceNames.Remove(endpointId);
        else CurrentSettings.DeviceNames[endpointId] = name.Trim();
        OnSettingsChanged();
    }

    public virtual DeviceDisplay GetDeviceDisplay(int index)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) index = 0;
        var output = CurrentSettings.Outputs[index];
        var name = index == 0 ? LaptopDeviceName : BluetoothDeviceName;
        var kind = index == 0 ? EndpointKind.LaptopSpeaker : EndpointKind.Bluetooth;
        var endpoint = new AudioEndpoint(output.EndpointId, name, kind, new AudioFormat(48_000, 2),
            index == 0 || BluetoothEndpointPresent);
        CurrentSettings.DeviceNames.TryGetValue(endpoint.Id, out var customName);
        return DeviceDisplayInfo.Describe(endpoint, new DeviceFacts(
            IsRunning: index == 0 ? LaptopRunning : BluetoothRunning,
            IsConnected: index == 0 || BluetoothEndpointPresent), customName);
    }

    public virtual DeviceDisplay GetEndpointDisplay(AudioEndpoint endpoint)
    {
        CurrentSettings.DeviceNames.TryGetValue(endpoint.Id, out var customName);
        return DeviceDisplayInfo.Describe(endpoint, customName: customName);
    }

    public virtual IReadOnlyList<(string Id, string DisplayName)> GetBluetoothCandidates()
    {
        var result = new List<(string, string)>();
        foreach (var endpoint in RenderEndpoints)
        {
            if (!DeviceSelection.IsSelectable(endpoint)) continue;
            result.Add((endpoint.Id, GetEndpointDisplay(endpoint).DisplayName));
        }
        return result;
    }

    public void SetBypass(bool bypass)
    {
        if (IsBypassed == bypass) return;
        IsBypassed = bypass;
        RebuildPlan();
        RaiseChanged();
    }

    public void SetSurroundIntensity(double percent)
    {
        CurrentSettings.SurroundIntensityPct = Math.Clamp(percent, 0, 100);
        OnSettingsChanged();
    }

    public void SetStereoWidth(double percent)
    {
        CurrentSettings.StereoWidthPct = Math.Clamp(percent, 0, 100);
        OnSettingsChanged();
    }

    public void SetBalance(int index, double balance)
    {
        EnsureOutputs();
        CurrentSettings.Outputs[index] = CurrentSettings.Outputs[index] with { Balance = Math.Clamp(balance, -1, 1) };
        OnSettingsChanged();
    }

    public void SetOutputVolume(int index, double percent)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        CurrentSettings.Outputs[index] = CurrentSettings.Outputs[index] with { VolumePct = Math.Clamp(percent, 0, 150) };
        OnSettingsChanged();
    }

    public void SetOutputEq(int index, bool? enabled = null, int? band = null, double? gainDb = null, bool reset = false)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        var output = CurrentSettings.Outputs[index];
        var gains = output.EqBandsDb is { Length: >= 5 } saved ? saved.Take(5).ToArray() : new double[5];
        if (reset) Array.Clear(gains);
        if (band is int slot && (uint)slot < 5 && gainDb is double gain) gains[slot] = Math.Clamp(gain, -6, 6);
        CurrentSettings.Outputs[index] = output with { EqEnabled = enabled ?? output.EqEnabled, EqBandsDb = gains };
        OnSettingsChanged();
    }

    public void SetOutputEq(int index, double[] gainsDb, bool enabled)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count || gainsDb.Length != 5) return;
        CurrentSettings.Outputs[index] = CurrentSettings.Outputs[index] with
        {
            EqEnabled = enabled,
            EqBandsDb = gainsDb.Select(x => Math.Clamp(x, -6, 6)).ToArray()
        };
        OnSettingsChanged();
    }

    public virtual Task<(double[] GainsDb, string Microphone)> AutoTuneOutputEqAsync(int index, CancellationToken token) =>
        throw new NotSupportedException("Microphone speaker tuning is available in the full audio app.");

    public void SetOutputMute(int index, bool mute)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        if (_soloSlot >= 0 && index != _soloSlot) return;
        CurrentSettings.Outputs[index] = CurrentSettings.Outputs[index] with { Mute = mute };
        OnSettingsChanged();
    }

    private int _soloSlot = -1;
    private bool _laptopMuteBeforeSolo;
    private bool _bluetoothMuteBeforeSolo;
    public int SoloSlot => _soloSlot;

    /// <summary>Solo mutes the other output and restores both mute states when toggled off.</summary>
    public void SetOutputSolo(int index, bool solo)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        if (solo)
        {
            if (_soloSlot == index) return;
            if (_soloSlot < 0)
            {
                _laptopMuteBeforeSolo = CurrentSettings.Outputs[0].Mute;
                _bluetoothMuteBeforeSolo = CurrentSettings.Outputs[1].Mute;
            }
            _soloSlot = index;
            for (var i = 0; i < 2; i++)
                CurrentSettings.Outputs[i] = CurrentSettings.Outputs[i] with { Mute = i != index };
        }
        else
        {
            if (_soloSlot != index) return;
            _soloSlot = -1;
            CurrentSettings.Outputs[0] = CurrentSettings.Outputs[0] with { Mute = _laptopMuteBeforeSolo };
            CurrentSettings.Outputs[1] = CurrentSettings.Outputs[1] with { Mute = _bluetoothMuteBeforeSolo };
        }
        OnSettingsChanged();
    }

    public void SetOutputRole(int index, string role)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        CurrentSettings.Outputs[index] = CurrentSettings.Outputs[index] with { Role = role };
        OnSettingsChanged();
    }

    public void SetAutoAlign(int index, bool enabled)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        CurrentSettings.Outputs[index] = CurrentSettings.Outputs[index] with { AutoAlign = enabled };
        OnSettingsChanged();
    }

    public void SetDelay(int index, double ms)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        CurrentSettings.Outputs[index] = CurrentSettings.Outputs[index] with { DelayMs = Math.Clamp(ms, 0, 500) };
        OnSettingsChanged();
    }

    public void SetTrim(int index, double ms)
    {
        EnsureOutputs();
        if ((uint)index >= CurrentSettings.Outputs.Count) return;
        CurrentSettings.Outputs[index] = CurrentSettings.Outputs[index] with { TrimMs = Math.Clamp(ms, -100, 100) };
        OnSettingsChanged();
    }

    public void SetLatencyProfile(string profile)
    {
        if (CurrentSettings.LatencyProfile == profile) return;
        CurrentSettings.LatencyProfile = profile;
        OnSettingsChanged();
        OnLatencyProfileChanged();
    }

    protected virtual void OnLatencyProfileChanged() => _ = RestartAsync();

    public void SetLoopbackFollowsEndpointVolume(bool value)
    {
        CurrentSettings.LoopbackFollowsEndpointVolume = value;
        OnSettingsChanged();
    }

    public void SetAppearance(string appearance)
    {
        CurrentSettings.Appearance = appearance;
        ThemeManager.Apply(appearance);
        OnSettingsChanged();
    }

    public void SetStartWithWindows(bool value)
    {
        CurrentSettings.StartWithWindows = value;
        ApplyStartWithWindows(value);
        OnSettingsChanged();
    }

    public void SetStartMinimized(bool value)
    {
        CurrentSettings.StartMinimized = value;
        OnSettingsChanged();
    }

    public void SetCloseToTray(bool value)
    {
        CurrentSettings.CloseToTray = value;
        OnSettingsChanged();
    }

    public virtual void SetKeepCableAsDefault(bool value)
    {
        CurrentSettings.KeepCableAsDefault = value;
        OnSettingsChanged();
        if (value) _ = ApplyDefaultsAsync();
    }

    public virtual void SetBluetoothEndpoint(string endpointId) { }
    public virtual void SetLaptopEndpoint(string endpointId) { }

    public virtual void SaveSettings() { }
    protected virtual void ScheduleSave() { }
    protected virtual void RebuildPlan() { }
    protected virtual void ApplyStartWithWindows(bool enabled) { }

    public void MarkWizardCompleted()
    {
        CurrentSettings.WizardCompleted = true;
        SaveSettings();
        Changed?.Invoke();
    }

    public virtual void ResetSettings()
    {
        _soloSlot = -1;
        CurrentSettings = new AppSettings();
        SaveSettings();
        RebuildPlan();
        Changed?.Invoke();
    }

    protected void EnsureOutputs()
    {
        if (CurrentSettings.Outputs.Count >= 2) return;
        while (CurrentSettings.Outputs.Count < 2)
            CurrentSettings.Outputs.Add(CurrentSettings.Outputs.Count == 0
                ? new OutputSettings("Laptop", "", OutputRoles.Front, 100, false, true, 150, 0, null, "LaptopSpeaker", true)
                : new OutputSettings("Bluetooth", "", OutputRoles.SurroundBass, 100, false, true, 0, 0, null, "Bluetooth", true));
    }

    protected void RaiseChanged() => Changed?.Invoke();

    protected void OnSettingsChanged()
    {
        RebuildPlan();
        ScheduleSave();
        RaiseChanged();
    }

    public virtual void Dispose() { }
}
