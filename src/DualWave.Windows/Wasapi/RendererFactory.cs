using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;

namespace DualWave.Windows.Wasapi;

public sealed class WasapiOutRendererFactory : IRenderEndpointFactory
{
    public IRenderEndpoint Create(AudioEndpoint endpoint, RenderStrategy strategy, int latencyMs) =>
        strategy == RenderStrategy.WaveOutEvent
            ? new WaveOutEventRenderer(endpoint, latencyMs)
            : new WasapiOutRenderer(endpoint, strategy, latencyMs);
}

public sealed class CustomRendererFactory : IRenderEndpointFactory
{
    public IRenderEndpoint Create(AudioEndpoint endpoint, RenderStrategy strategy, int latencyMs) =>
        new CustomWasapiRenderer(endpoint, Math.Max(20, latencyMs));
}

public static class RendererFactory
{
    public static IRenderEndpointFactory Create(TuningConfig tuning) =>
        tuning.Renderer.Equals("custom", StringComparison.OrdinalIgnoreCase)
            ? new CustomRendererFactory()
            : new WasapiOutRendererFactory();
}
