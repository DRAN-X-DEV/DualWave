using DualWave.Core.Abstractions;

namespace DualWave.Windows.Capture;

/// <summary>No capture mode can run: no cable, no Bluetooth, or neither output works.</summary>
public sealed class CaptureModeNotAvailable : ICaptureMode
{
    private readonly string _reason;
    public string Name => "Not available";
    public CaptureModeCapabilities Capabilities => new(false, false, false, false, false, _reason);
    public bool IsAvailable() => false;

    public CaptureModeNotAvailable(string reason) => _reason = reason;

    public void Start() => throw new InvalidOperationException(_reason);
    public void Stop() { }
    public void Dispose() { }
}
