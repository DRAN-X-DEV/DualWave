namespace DualWave.Core.Sync;

public static class LatencyAligner
{
    /// <summary>Delays the earlier output and adds the preset Haas offset to Bluetooth.</summary>
    public static (double LaptopDelayMs, double BluetoothDelayMs) Compute(double laptopMeasuredMs, double bluetoothMeasuredMs,
        double haasMs, double laptopTrimMs = 0, double bluetoothTrimMs = 0, double maxDelayMs = 500)
    {
        var laptop = Math.Clamp(bluetoothMeasuredMs - laptopMeasuredMs + laptopTrimMs, 0, maxDelayMs);
        var bluetooth = Math.Clamp(Math.Max(0, laptopMeasuredMs - bluetoothMeasuredMs) + haasMs + bluetoothTrimMs, 0, maxDelayMs);
        return (laptop, bluetooth);
    }

    public static (double LaptopDelayMs, double BluetoothDelayMs) FromDelta(double deltaMs, double haasMs,
        double laptopTrimMs = 0, double bluetoothTrimMs = 0, double maxDelayMs = 500) =>
        Compute(0, deltaMs, haasMs, laptopTrimMs, bluetoothTrimMs, maxDelayMs);
}

/// <summary>7.5 A/V lag readout. The estimate is the slowest running output, including Bluetooth radio latency.</summary>
public static class AvLagEstimator
{
    public sealed record OutputLatency(double CaptureBufferMs, double DspLatencyMs, double FifoTargetMs, double ResamplerLatencyMs,
        double RenderBufferMs, double StreamLatencyMs, double RadioMs)
    {
        public double TotalMs => CaptureBufferMs + DspLatencyMs + FifoTargetMs + ResamplerLatencyMs + RenderBufferMs + StreamLatencyMs + RadioMs;
    }

    public static double Estimate(IReadOnlyList<OutputLatency> runningOutputs, double? measuredTotalMs = null)
    {
        if (measuredTotalMs is > 0) return measuredTotalMs.Value;
        return runningOutputs.Count == 0 ? 0 : runningOutputs.Max(x => x.TotalMs);
    }

    public static string Describe(double lagMs) =>
        $"Audio is about {Math.Round(lagMs):F0} ms behind video. In your video player, move audio EARLIER by about {Math.Round(lagMs):F0} ms " +
        "(VLC: Tools → Track Synchronization; mpv: audio-delay; MPC-HC: audio time shift). Browser streaming cannot be adjusted.";
}
