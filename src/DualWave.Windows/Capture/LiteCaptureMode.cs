using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Windows.Wasapi;

namespace DualWave.Windows.Capture;

/// <summary>
/// Lite mode: no driver, no admin. Bluetooth is the Windows default output, so Windows plays
/// to it natively. DualWave captures the Bluetooth loopback and renders a delayed copy to the
/// laptop speakers. The Bluetooth feed is not processed by DualWave (played natively by Windows).
/// </summary>
public sealed class LiteCaptureMode : ICaptureMode
{
    private readonly EndpointCatalog _catalog;
    private readonly TuningConfig _tuning;
    private readonly IRenderEndpointFactory _rendererFactory;
    private WindowsAudioEngine? _engine;
    private readonly object _lock = new();
    private bool _disposed;

    public string Name => "Lite";
    public CaptureModeCapabilities Capabilities => new(
        SupportsDspPresets: false,
        SupportsPerSpeakerDelay: false,
        SupportsBluetoothProcessing: false,
        RequiresAdmin: false,
        RequiresDriver: false,
        "Mirrors the secondary playback endpoint to the primary output. Windows plays the secondary stream directly.");

    public LiteCaptureMode(EndpointCatalog catalog, TuningConfig tuning, IRenderEndpointFactory rendererFactory)
    {
        _catalog = catalog;
        _tuning = tuning;
        _rendererFactory = rendererFactory;
    }

    public bool IsAvailable()
    {
        try
        {
            return DeviceSelection.ChooseTwoOutputs(_catalog.GetRenderEndpoints(), null, null).Second is not null;
        }
        catch { return false; }
    }

    public void Start()
    {
        lock (_lock)
        {
            if (_engine is not null || _disposed) return;
            var endpoints = _catalog.GetRenderEndpoints();
            var pair = DeviceSelection.ChooseTwoOutputs(endpoints, null, null);
            var laptop = pair.First ?? throw new InvalidOperationException("Connect a primary playback output.");
            var bluetooth = pair.Second ?? throw new InvalidOperationException("Connect a second playback output.");

            // Bluetooth path is discarded: Windows plays to it natively. DualWave only renders
            // the delayed laptop copy so there is no echo.
            var nullBt = new AudioEndpoint(bluetooth.Id + "|null", "Bluetooth (native)", EndpointKind.Bluetooth,
                bluetooth.Format, true);
            var latencyMs = _tuning.LatencyProfiles.TryGetValue("Balanced", out var p) ? p.BufferMs : 50;
            var routing = new RoutingConfig();
            var cached = new int?[] { null, null };
            var engine = new WindowsAudioEngine(
                bluetooth, [laptop, nullBt], routing,
                rendererFactory: new NullRendererFactory(_rendererFactory),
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

    /// <summary>Renders the real laptop endpoint and a null endpoint for the discarded Bluetooth path.</summary>
    private sealed class NullRendererFactory : IRenderEndpointFactory
    {
        private readonly IRenderEndpointFactory _inner;
        public NullRendererFactory(IRenderEndpointFactory inner) => _inner = inner;
        public IRenderEndpoint Create(AudioEndpoint endpoint, RenderStrategy strategy, int latencyMs)
        {
            if (endpoint.Id.EndsWith("|null", StringComparison.OrdinalIgnoreCase))
                return new NullRenderEndpoint(endpoint);
            return _inner.Create(endpoint, strategy, latencyMs);
        }
    }
}
