using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Windows.Wasapi;

namespace DualWave.Windows.Capture;

/// <summary>Full mode: captures the virtual cable loopback and renders to both laptop and
/// Bluetooth speakers with full DSP, presets, per-speaker delay, and calibration.</summary>
public sealed class FullCaptureMode : ICaptureMode
{
    private readonly EndpointCatalog _catalog;
    private readonly TuningConfig _tuning;
    private readonly IRenderEndpointFactory _rendererFactory;
    private WindowsAudioEngine? _engine;
    private readonly object _lock = new();
    private bool _disposed;

    private static AudioEndpoint? FindFirst(IEnumerable<AudioEndpoint> endpoints,
        Func<AudioEndpoint, bool> predicate)
    {
        foreach (var endpoint in endpoints)
            if (predicate(endpoint)) return endpoint;
        return null;
    }

    public string Name => "Full";
    public CaptureModeCapabilities Capabilities => new(
        SupportsDspPresets: true,
        SupportsPerSpeakerDelay: true,
        SupportsBluetoothProcessing: true,
        RequiresAdmin: true,
        RequiresDriver: true,
        "Captures the virtual cable loopback and renders to both speakers with full DSP.");

    public FullCaptureMode(EndpointCatalog catalog, TuningConfig tuning, IRenderEndpointFactory rendererFactory)
    {
        _catalog = catalog;
        _tuning = tuning;
        _rendererFactory = rendererFactory;
    }

    public bool IsAvailable()
    {
        try
        {
            return _catalog.GetRenderEndpoints().Any(x =>
                x.Kind == EndpointKind.VirtualCable && x.IsActive);
        }
        catch { return false; }
    }

    public void Start()
    {
        lock (_lock)
        {
            if (_engine is not null || _disposed) return;
            var endpoints = _catalog.GetRenderEndpoints();
            var cable = FindFirst(endpoints, x => x.Kind == EndpointKind.VirtualCable && x.IsActive)
                ?? throw new InvalidOperationException("No active virtual cable endpoint for Full mode.");
            var pair = DeviceSelection.ChooseTwoOutputs(endpoints, null, null);
            var laptop = pair.First ?? throw new InvalidOperationException("Connect a primary playback output.");
            var bluetooth = pair.Second ?? new AudioEndpoint("", "Secondary output", EndpointKind.Other, new AudioFormat(48_000, 2), false);

            var latencyMs = _tuning.LatencyProfiles.TryGetValue("Balanced", out var p) ? p.BufferMs : 50;
            var routing = new RoutingConfig();
            var cached = new int?[] { null, null };
            var engine = new WindowsAudioEngine(
                cable, [laptop, bluetooth], routing,
                rendererFactory: _rendererFactory,
                cachedStrategies: cached,
                latencyMs: latencyMs,
                smokeTestSeconds: Math.Max(0, _tuning.SmokeTestSeconds),
                openRetries: _tuning.OpenRetries,
                retryWaitMs: _tuning.RetryWaitMs,
                enableNotifications: true);
            engine.Start();
            _engine = engine;
        }
    }

    public void Stop()
    {
        lock (_lock)
        {
            _engine?.Dispose();
            _engine = null;
        }
    }

    public bool IsRunning => _engine is not null && _engine.BothRunning;
    public AudioPathDiagnostics[] GetDiagnostics() => _engine?.GetDiagnostics() ?? [];
    public double EstimateAvLagMs() => _engine?.EstimateAvLagMs() ?? 0;

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed) return;
            _disposed = true;
            _engine?.Dispose();
            _engine = null;
        }
    }
}
