namespace DualWave.Core.Abstractions;

public readonly record struct AudioFormat(int SampleRate, int Channels);
public readonly record struct AudioEndpoint(string Id, string Name, EndpointKind Kind, AudioFormat Format, bool IsActive);
public enum EndpointKind { LaptopSpeaker, Bluetooth, VirtualCable, Other }
public enum EndpointState { Unassigned, Opening, Running, Faulted, Reconnecting, DisabledByUser }

public interface IAudioCaptureSource : IDisposable
{
    AudioFormat Format { get; }
    bool TryRead(Span<float> interleavedStereo, out int frames, out bool silent);
}
public interface IRenderEndpoint : IDisposable
{
    AudioEndpoint Endpoint { get; }
    bool TryWrite(ReadOnlySpan<float> interleavedStereo, int frames, out int writtenFrames);
    /// <summary>Format the renderer expects from the engine. Defaults to the endpoint mix format.</summary>
    AudioFormat InputFormat => Endpoint.Format;
    /// <summary>Discard buffered input after an open smoke test.</summary>
    void Flush() { }
    /// <summary>True when the renderer has stopped because of an asynchronous device error.</summary>
    bool IsFaulted => false;
    Exception? Fault => null;
    /// <summary>True for a sink that accepts samples but does not play them on a physical output.</summary>
    bool IsSilentSink => false;
}
public interface IEndpointCatalog { IReadOnlyList<AudioEndpoint> GetRenderEndpoints(); IReadOnlyList<AudioEndpoint> GetCaptureEndpoints(); }
public interface IDefaultDeviceService
{
    (string? Console, string? Multimedia) GetDefaults();
    bool SetDefault(string endpointId, out string? error);
    bool Restore((string? Console, string? Multimedia) defaults, out string? error);
}
public interface IClock { long Timestamp { get; } long Frequency { get; } }
public interface IBluetoothInfo { bool TryGetStatus(string endpointId, out bool connected, out byte? batteryPercent); }
public interface IAuraLogger { void Info(string message); void Warning(string message); void Error(string message); }

public sealed class StopwatchClock : IClock
{
    public long Timestamp => System.Diagnostics.Stopwatch.GetTimestamp();
    public long Frequency => System.Diagnostics.Stopwatch.Frequency;
}
