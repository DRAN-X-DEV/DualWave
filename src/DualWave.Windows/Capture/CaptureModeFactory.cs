using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Windows.Wasapi;

namespace DualWave.Windows.Capture;

/// <summary>Builds the concrete capture mode for a decision.</summary>
public sealed class CaptureModeFactory
{
    private readonly EndpointCatalog _catalog;
    private readonly TuningConfig _tuning;
    private readonly IRenderEndpointFactory _rendererFactory;

    public CaptureModeFactory(EndpointCatalog catalog, TuningConfig tuning,
        IRenderEndpointFactory rendererFactory)
    {
        _catalog = catalog;
        _tuning = tuning;
        _rendererFactory = rendererFactory;
    }

    public ICaptureMode Create(CaptureModeDecision decision, string? notAvailableReason = null) => decision switch
    {
        CaptureModeDecision.Full => new FullCaptureMode(_catalog, _tuning, _rendererFactory),
        CaptureModeDecision.Lite => new LiteCaptureMode(_catalog, _tuning, _rendererFactory),
        CaptureModeDecision.NotAvailable => new CaptureModeNotAvailable(notAvailableReason ??
            "No virtual cable and no Bluetooth speaker are available."),
        _ => throw new ArgumentOutOfRangeException(nameof(decision), decision, null)
    };
}
