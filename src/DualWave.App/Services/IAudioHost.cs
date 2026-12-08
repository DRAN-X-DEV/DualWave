using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Core.Sync;

namespace DualWave.App.Services;

public interface IAudioHost : IDisposable
{
    AppSettings Settings { get; }
    TuningConfig Tuning { get; }
    bool IsInitialized { get; }
    string? Error { get; }
    event Action? Changed;
    event Action<string, string>? BluetoothSwitchOffered;

    string LaptopDeviceName { get; }
    string BluetoothDeviceName { get; }
    string? BluetoothId { get; }
    bool LaptopRunning { get; }
    bool BluetoothRunning { get; }
    bool BluetoothReconnecting { get; }
    bool BothRunning { get; }
    bool IsPaused { get; }
    bool IsBypassed { get; }
    bool IsLiteMode { get; }
    string CaptureModeName { get; }
    string? BluetoothError { get; }
    bool BluetoothEndpointPresent { get; }
    int? BluetoothBatteryPercent { get; }
    string BluetoothMonitorStatus { get; }
    MeterValues ReadMeter(int path);
    EngineParams Plan { get; }
    double EstimateAvLagMs();
    string DiagnosticsText { get; }
    IReadOnlyList<AudioEndpoint> RenderEndpoints { get; }
    AudioEndpoint? CableEndpoint { get; }

    Task InitializeAsync();
    Task RestartAsync();
    Task SetPausedAsync(bool paused);
    Task<bool> ReconnectBluetoothAsync();
    void RefreshDevices();
    void SetMasterVolume(double percent);
    void SetLoudness(double decibels);
    void SetMasterMute(bool mute);
    void SetPreset(string preset);
    void SetBypass(bool bypass);
    void SetForceLiteMode(bool value);
    void RenameDevice(int index, string name);
    DeviceDisplay GetDeviceDisplay(int index);
    DeviceDisplay GetEndpointDisplay(AudioEndpoint endpoint);
    /// <summary>Connected Bluetooth outputs with their cleaned display names, for the card picker.</summary>
    IReadOnlyList<(string Id, string DisplayName)> GetBluetoothCandidates();
    void SetSurroundIntensity(double percent);
    void SetStereoWidth(double percent);
    void SetBalance(int index, double balance);
    void SetOutputVolume(int index, double percent);
    void SetOutputEq(int index, bool? enabled = null, int? band = null, double? gainDb = null, bool reset = false);
    void SetOutputEq(int index, double[] gainsDb, bool enabled);
    Task<(double[] GainsDb, string Microphone)> AutoTuneOutputEqAsync(int index, CancellationToken token);
    void SetOutputMute(int index, bool mute);
    void SetOutputSolo(int index, bool solo);
    int SoloSlot { get; }
    void SetOutputRole(int index, string role);
    void SetAutoAlign(int index, bool enabled);
    void SetDelay(int index, double ms);
    void SetTrim(int index, double ms);
    void SetLatencyProfile(string profile);
    void SetLoopbackFollowsEndpointVolume(bool value);
    void SetAppearance(string appearance);
    void SetStartWithWindows(bool value);
    void SetStartMinimized(bool value);
    void SetCloseToTray(bool value);
    void SetKeepCableAsDefault(bool value);
    void SetBluetoothEndpoint(string endpointId);
    void SetLaptopEndpoint(string endpointId);
    void SaveSettings();
    void MarkWizardCompleted();
    void ResetSettings();

    Task<CalibrationResult> CalibrateAsync(string preset, IProgress<CalibrationProgress>? progress, CancellationToken token);
    Task<double> MeasureAvLagAsync(string preset, IProgress<CalibrationProgress>? progress, CancellationToken token);
    Task<(bool Ok, string Message, RenderStrategy? Strategy)> SmokeTestAsync(AudioEndpoint endpoint, CancellationToken token);
    Task PlayTestToneAsync(int outputIndex, CancellationToken token);
    Task<(bool Ok, string Message)> ApplyDefaultsAsync();
    string CopyDiagnosticsText();
    string RunSilenceChecks();
}
