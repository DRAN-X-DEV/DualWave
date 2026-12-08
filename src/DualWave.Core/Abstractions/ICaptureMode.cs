namespace DualWave.Core.Abstractions;

/// <summary>Capabilities reported by a capture mode so the UI can show what is and isn't available.</summary>
public sealed record CaptureModeCapabilities(
    bool SupportsDspPresets,
    bool SupportsPerSpeakerDelay,
    bool SupportsBluetoothProcessing,
    bool RequiresAdmin,
    bool RequiresDriver,
    string Description);

/// <summary>
/// An audio capture mode. Full mode uses a virtual cable to capture and split Windows audio.
/// Lite mode captures the loopback of the Bluetooth endpoint that Windows is already playing to,
/// and renders only a delayed copy to the laptop speakers. NotAvailable means neither can run.
/// </summary>
public interface ICaptureMode : IDisposable
{
    string Name { get; }
    CaptureModeCapabilities Capabilities { get; }
    bool IsAvailable();
    void Start();
    void Stop();
}
