using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace DualWave.Windows.Calibration;

/// <summary>
/// Shared-mode WASAPI microphone capture for calibration. The laptop microphone is chosen
/// explicitly; Bluetooth Hands-Free/headset capture endpoints are never opened.
/// </summary>
public sealed class MicrophoneRecorder : IDisposable
{
    private static readonly Guid FloatSubtype = new("00000003-0000-0010-8000-00aa00389b71");
    private static readonly Guid PcmSubtype = new("00000001-0000-0010-8000-00aa00389b71");
    private readonly MMDevice _device;
    private readonly WasapiCapture _capture;
    private readonly List<byte> _bytes = [];
    private readonly object _lock = new();
    private long _startTick;
    private int _disposed;

    private MicrophoneRecorder(MMDevice device)
    {
        _device = device;
        _capture = new WasapiCapture(device, useEventSync: true, audioBufferMillisecondsLength: 100);
        _capture.DataAvailable += OnDataAvailable;
        _capture.RecordingStopped += OnRecordingStopped;
    }

    public int SampleRate => _capture.WaveFormat.SampleRate;
    public int Channels => _capture.WaveFormat.Channels;
    public string DeviceName => _device.FriendlyName;

    public static MicrophoneRecorder OpenLaptopMicrophone()
    {
        using var enumerator = new MMDeviceEnumerator();
        MMDevice? selected = null;
        try
        {
            MMDevice? preferred = null;
            try { preferred = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Multimedia); }
            catch (Exception) { }
            if (preferred is not null)
            {
                if (IsLaptopMicrophone(preferred)) selected = preferred;
                else preferred.Dispose();
            }

            if (selected is null)
            {
                var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active);
                foreach (var device in devices)
                {
                    if (selected is null && IsLaptopMicrophone(device)) selected = device;
                    else device.Dispose();
                }
            }
        }
        catch
        {
            selected?.Dispose();
            throw;
        }

        if (selected is null)
            throw new InvalidOperationException(
                "No laptop microphone was found. Disconnect the Bluetooth headset/hands-free device or choose the laptop microphone in Windows Sound settings.");

        try { return new MicrophoneRecorder(selected); }
        catch { selected.Dispose(); throw; }
    }

    private static bool IsLaptopMicrophone(MMDevice device)
    {
        var name = device.FriendlyName;
        if (name.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Headset", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("Bluetooth", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("CABLE", StringComparison.OrdinalIgnoreCase) ||
            name.Contains("VB-Audio", StringComparison.OrdinalIgnoreCase))
            return false;
        try
        {
            var instanceId = device.Properties[PropertyKeys.PKEY_Device_InstanceId].Value?.ToString() ?? "";
            if (instanceId.Contains("BTH", StringComparison.OrdinalIgnoreCase)) return false;
        }
        catch (Exception) { }
        return true;
    }

    public void Start()
    {
        lock (_lock) { _bytes.Clear(); _startTick = Environment.TickCount64; }
        _capture.StartRecording();
    }

    /// <summary>Stops capture and returns mono samples plus the tick at which recording started.</summary>
    public (float[] Samples, long StartTick) Stop()
    {
        _capture.StopRecording();
        Thread.Sleep(60);
        byte[] bytes;
        long startTick;
        lock (_lock) { bytes = _bytes.ToArray(); startTick = _startTick; }
        return (ToMono(bytes, _capture.WaveFormat), startTick);
    }

    private void OnDataAvailable(object? sender, WaveInEventArgs e)
    {
        lock (_lock) _bytes.AddRange(e.Buffer.AsSpan(0, e.BytesRecorded).ToArray());
    }

    private void OnRecordingStopped(object? sender, StoppedEventArgs e) { }

    private static float[] ToMono(byte[] bytes, WaveFormat format)
    {
        var channels = format.Channels;
        var bytesPerSample = format.BitsPerSample / 8;
        if (channels < 1 || bytesPerSample < 1) return [];
        var frameBytes = channels * bytesPerSample;
        var frames = bytes.Length / frameBytes;
        var result = new float[frames];
        var extensible = format as WaveFormatExtensible;
        var isFloat = format.Encoding == WaveFormatEncoding.IeeeFloat || extensible?.SubFormat == FloatSubtype;
        var isPcm = format.Encoding == WaveFormatEncoding.Pcm || extensible?.SubFormat == PcmSubtype;
        if (!isFloat && !isPcm && format.BitsPerSample == 32) isFloat = true;

        for (var frame = 0; frame < frames; frame++)
        {
            double sum = 0;
            for (var channel = 0; channel < channels; channel++)
            {
                var offset = (frame * channels + channel) * bytesPerSample;
                sum += isFloat && bytesPerSample == 4
                    ? BitConverter.ToSingle(bytes, offset)
                    : bytesPerSample switch
                    {
                        2 => BitConverter.ToInt16(bytes, offset) / 32768f,
                        3 => Read24(bytes, offset),
                        4 => BitConverter.ToInt32(bytes, offset) / 2147483648f,
                        _ => 0
                    };
            }
            result[frame] = (float)(sum / channels);
        }
        return result;
    }

    private static float Read24(byte[] bytes, int offset)
    {
        var value = bytes[offset] | (bytes[offset + 1] << 8) | (bytes[offset + 2] << 16);
        if ((value & 0x800000) != 0) value |= unchecked((int)0xFF000000);
        return value / 8388608f;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _capture.DataAvailable -= OnDataAvailable;
        _capture.RecordingStopped -= OnRecordingStopped;
        _capture.Dispose();
        _device.Dispose();
    }
}
