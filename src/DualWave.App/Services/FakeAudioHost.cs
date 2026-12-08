using DualWave.App.Themes;
using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Core.Sync;

namespace DualWave.App.Services;

/// <summary>Deterministic demo data for the UI gallery, screenshots, and hardware-free UI tests.</summary>
public sealed class FakeAudioHost : AudioHostBase
{
    public const string LaptopId = "fake-laptop";
    public const string BluetoothEndpointId = "fake-bluetooth";
    public const string SecondBluetoothEndpointId = "fake-bluetooth-2";
    public const string CableId = "fake-cable";
    private static readonly AudioEndpoint Laptop = new(LaptopId, "Speakers (Realtek(R) Audio)", EndpointKind.LaptopSpeaker, new AudioFormat(48_000, 2), true);
    private static readonly AudioEndpoint Bluetooth = new(BluetoothEndpointId, "Headphones (Croma 10W CRSP1520)", EndpointKind.Bluetooth, new AudioFormat(48_000, 2), true);
    private static readonly AudioEndpoint SecondBluetooth = new(SecondBluetoothEndpointId, "Kopfhörer (Küche BT700)", EndpointKind.Bluetooth, new AudioFormat(48_000, 2), true);
    private static readonly AudioEndpoint Cable = new(CableId, "CABLE Input (VB-Audio Virtual Cable)", EndpointKind.VirtualCable, new AudioFormat(48_000, 2), true);
    private bool _paused;

    public FakeAudioHost()
    {
        CurrentSettings = CreateDemoSettings();
        CurrentTuning = new TuningConfig();
    }

    public static AppSettings CreateDemoSettings() => new()
    {
        WizardCompleted = true,
        Preset = "CinemaSurround",
        MasterVolumePct = 72,
        LatencyProfile = "Balanced",
        Outputs =
        [
            new OutputSettings("Laptop", LaptopId, OutputRoles.Front, 100, false, true, 150, 0, 40, "LaptopSpeaker", true, 1),
            new OutputSettings("Bluetooth", BluetoothEndpointId, OutputRoles.SurroundBass, 96, false, true, 0, 0, 250, "Bluetooth", true, 1)
        ]
    };

    public override string LaptopDeviceName => Laptop.Name;
    public override string BluetoothDeviceName => Bluetooth.Name;
    public override string? BluetoothId => Bluetooth.Id;
    public override bool LaptopRunning => !_paused;
    public override bool BluetoothRunning => !_paused;
    public override bool BluetoothReconnecting => false;
    public override string? BluetoothError => null;
    public override bool BluetoothEndpointPresent => true;
    public override int? BluetoothBatteryPercent => 80;
    public override string BluetoothMonitorStatus => "Connected";
    public override IReadOnlyList<AudioEndpoint> RenderEndpoints => [Laptop, Bluetooth, SecondBluetooth, Cable];
    public override AudioEndpoint? CableEndpoint => Cable;

    public override async Task InitializeAsync() => await Task.Delay(250).ConfigureAwait(false);

    public override Task SetPausedAsync(bool paused)
    {
        IsPaused = _paused = paused;
        RaiseChanged();
        return Task.CompletedTask;
    }

    public override Task<bool> ReconnectBluetoothAsync()
    {
        RaiseChanged();
        return Task.FromResult(true);
    }

    public override DeviceDisplay GetDeviceDisplay(int index)
    {
        EnsureOutputs();
        var output = CurrentSettings.Outputs[index];
        var endpoint = RenderEndpoints.FirstOrDefault(candidate => candidate.Id == output.EndpointId);
        if (string.IsNullOrEmpty(endpoint.Id)) endpoint = index == 0 ? Laptop : Bluetooth;
        CurrentSettings.DeviceNames.TryGetValue(endpoint.Id, out var customName);
        var facts = new DeviceFacts(
            FormFactor: "Speakers",
            EnumeratorName: endpoint.Kind == EndpointKind.Bluetooth ? "BTHENUM" : "HDAUDIO",
            BluetoothClassOfDevice: endpoint.Kind == EndpointKind.Bluetooth ? (0x04u << 8) | (0x04u << 2) : null,
            HasBattery: endpoint.Kind == EndpointKind.LaptopSpeaker ? true : null,
            IsRunning: index == 0 ? LaptopRunning : BluetoothRunning,
            IsConnected: index == 0 || BluetoothEndpointPresent,
            Status: IsPaused ? "Paused" : index == 1 && !BluetoothEndpointPresent ? "Bluetooth speaker not connected"
                : index == 0 ? "Connected" : "Connected");
        return DeviceDisplayInfo.Describe(endpoint, facts, customName);
    }

    public override DeviceDisplay GetEndpointDisplay(AudioEndpoint endpoint)
    {
        CurrentSettings.DeviceNames.TryGetValue(endpoint.Id, out var customName);
        var facts = new DeviceFacts(
            FormFactor: endpoint.Kind == EndpointKind.Bluetooth ? "Speakers" : null,
            EnumeratorName: endpoint.Kind == EndpointKind.Bluetooth ? "BTHENUM" : "HDAUDIO",
            BluetoothClassOfDevice: endpoint.Kind == EndpointKind.Bluetooth ? (0x04u << 8) | (0x04u << 2) : null,
            HasBattery: endpoint.Kind == EndpointKind.LaptopSpeaker ? true : null,
            IsRunning: endpoint.Id == BluetoothEndpointId && BluetoothRunning,
            IsConnected: endpoint.IsActive);
        return DeviceDisplayInfo.Describe(endpoint, facts, customName);
    }

    public override MeterValues ReadMeter(int path)
    {
        var t = Environment.TickCount64 / 1000.0;
        var level = path == 0
            ? 0.16 + 0.24 * Math.Abs(Math.Sin(t * 1.7))
            : 0.10 + 0.20 * Math.Abs(Math.Sin(t * 1.1 + 0.9));
        return new MeterValues((float)level, (float)(level * 0.72), (float)level);
    }

    public override EngineParams Plan => RoutingPlan.Compute(
        RoutingConfig.FromSettings(CurrentSettings, CurrentTuning) with { Bypass = IsBypassed }, LaptopRunning, BluetoothRunning);

    public override double EstimateAvLagMs() => 180;
    public override string DiagnosticsText =>
        "Speaker A: Running; FIFO 20.0 ms; drift 12 ppm; xruns 0; resyncs 0; reconnects 0; strategy S1" +
        Environment.NewLine +
        "Croma 10W CRSP1520: Running; FIFO 30.0 ms; drift -8 ppm; xruns 0; resyncs 0; reconnects 0; strategy S1" +
        Environment.NewLine + "Demo mode — no audio hardware is open.";

    public override async Task<CalibrationResult> CalibrateAsync(string preset, IProgress<CalibrationProgress>? progress, CancellationToken token)
    {
        for (var run = 1; run <= 5; run++)
        {
            await Task.Delay(420, token).ConfigureAwait(false);
            var delta = 210 + (run - 3) * 1.4;
            progress?.Report(new CalibrationProgress(run, 5, true, delta, 40 + run * .2, 250 + run * .2));
        }
        var result = new CalibrationResult(40, 250, 210, 5, 5, 210, 14, []);
        CalibrationSettings.Apply(CurrentSettings, result);
        CurrentSettings.MeasuredAvLagMs = 180;
        RaiseChanged();
        return result;
    }

    public override async Task<(bool Ok, string Message, RenderStrategy? Strategy)> SmokeTestAsync(AudioEndpoint endpoint, CancellationToken token)
    {
        await Task.Delay(650, token).ConfigureAwait(false);
        return (true, "Sound check passed with S1.", RenderStrategy.WasapiOutEventProfile);
    }

    public override async Task PlayTestToneAsync(int outputIndex, CancellationToken token) =>
        await Task.Delay(1000, token).ConfigureAwait(false);

    public override Task<(bool Ok, string Message)> ApplyDefaultsAsync() =>
        Task.FromResult((true, "Windows is sending audio through DualWave."));

    public override void SetBluetoothEndpoint(string endpointId) => SetOutputEndpoint(1, endpointId);

    public override void SetLaptopEndpoint(string endpointId) => SetOutputEndpoint(0, endpointId);

    private void SetOutputEndpoint(int index, string endpointId)
    {
        EnsureOutputs();
        var outputs = CurrentSettings.Outputs;
        if (outputs[1 - index].EndpointId == endpointId)
            outputs[1 - index] = outputs[1 - index] with { EndpointId = outputs[index].EndpointId };
        outputs[index] = outputs[index] with { EndpointId = endpointId, Strategy = 1 };
        OnSettingsChanged();
    }

    public override void ResetSettings()
    {
        CurrentSettings = CreateDemoSettings();
        ThemeManager.Apply(CurrentSettings.Appearance);
        RaiseChanged();
    }
}
