using System.Runtime.InteropServices;
using DualWave.Core.Abstractions;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace DualWave.Windows.Wasapi;

/// <summary>Shared-mode event loopback reader for a render endpoint.</summary>
public sealed class WasapiLoopbackSource : IAudioCaptureSource
{
    private readonly MMDevice _device; private readonly AudioClient _client; private readonly AudioCaptureClient _capture;
    private readonly EventWaitHandle _event; private readonly int _channels; private readonly int _bits; private readonly bool _float;
    private readonly float[] _channelScratch = new float[8];
    private bool _disposed;
    private long _discontinuities;
    private IntPtr _pendingPtr; private int _pendingFrames, _pendingOffset; private bool _packetSilent;
    public WasapiLoopbackSource(string endpointId)
    {
        using var enumerator = new MMDeviceEnumerator();
        _device = enumerator.GetDevice(endpointId);
        AudioClient? client = null;
        AudioCaptureClient? capture = null;
        EventWaitHandle? signal = null;
        try
        {
            _client = client = _device.AudioClient;
            var format = _client.MixFormat; _channels = format.Channels; _bits = format.BitsPerSample;
            var extensible = format as WaveFormatExtensible;
            _float = format.Encoding == WaveFormatEncoding.IeeeFloat || extensible?.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71");
            var pcm = format.Encoding == WaveFormatEncoding.Pcm || extensible?.SubFormat == new Guid("00000001-0000-0010-8000-00aa00389b71");
            if (_channels is < 1 or > 8 || !(_float && _bits == 32) && !(_bits == 16 && pcm)) throw new NotSupportedException($"Unsupported loopback format: {format}.");
            Format = new AudioFormat(format.SampleRate, 2); _client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.Loopback | AudioClientStreamFlags.EventCallback, 1_000_000, 0, format, Guid.Empty);
            _event = signal = new EventWaitHandle(false, EventResetMode.AutoReset); _client.SetEventHandle(_event.SafeWaitHandle.DangerousGetHandle()); _capture = capture = _client.AudioCaptureClient; _client.Start();
        }
        catch
        {
            capture?.Dispose();
            client?.Dispose();
            signal?.Dispose();
            _device.Dispose();
            throw;
        }
    }
    public AudioFormat Format { get; }
    public long Discontinuities => Interlocked.Read(ref _discontinuities);
    public bool TryRead(Span<float> stereo, out int frames, out bool silent)
    {
        frames = 0; silent = false; if ((stereo.Length & 1) != 0) throw new ArgumentException("Stereo buffer required.");
        if (stereo.IsEmpty) return false;
        if (_pendingFrames == 0)
        {
            if (_capture.GetNextPacketSize() <= 0 &&
                (!_event.WaitOne(100) || _capture.GetNextPacketSize() <= 0)) return false;
            _pendingPtr = _capture.GetBuffer(out _pendingFrames, out var flags); _pendingOffset = 0; _packetSilent = (flags & AudioClientBufferFlags.Silent) != 0;
            if ((flags & AudioClientBufferFlags.DataDiscontinuity) != 0)
                Interlocked.Increment(ref _discontinuities);
        }
        frames = Math.Min(Math.Min(stereo.Length / 2, _pendingFrames - _pendingOffset), 4096); silent = _packetSilent;
        var packetPtr = IntPtr.Add(_pendingPtr, _pendingOffset * _channels * (_bits / 8));
        ConvertPacket(packetPtr, frames, stereo);
        _pendingOffset += frames;
        if (_pendingOffset == _pendingFrames) { _capture.ReleaseBuffer(_pendingFrames); _pendingFrames = 0; _pendingPtr = IntPtr.Zero; }
        return true;
    }
    private void ConvertPacket(IntPtr ptr, int frames, Span<float> destination)
    {
        if (_packetSilent) { destination[..(frames * 2)].Clear(); return; }
        var bytesPerSample = _bits / 8;
        for (var frame = 0; frame < frames; frame++)
        {
            for (var channel = 0; channel < _channels; channel++)
            {
                var offset = (frame * _channels + channel) * bytesPerSample;
                _channelScratch[channel] = _float
                    ? BitConverter.Int32BitsToSingle(Marshal.ReadInt32(ptr, offset))
                    : Marshal.ReadInt16(ptr, offset) / 32768f;
            }
            float left, right;
            if (_channels == 1) left = right = _channelScratch[0];
            else if (_channels == 6) { left = (_channelScratch[0] + .7071f * _channelScratch[2] + .7071f * _channelScratch[4]) / 1.7071f; right = (_channelScratch[1] + .7071f * _channelScratch[2] + .7071f * _channelScratch[5]) / 1.7071f; }
            else if (_channels == 8) { left = (_channelScratch[0] + .7071f * _channelScratch[2] + .7071f * (_channelScratch[4] + _channelScratch[6])) / 2.4142f; right = (_channelScratch[1] + .7071f * _channelScratch[2] + .7071f * (_channelScratch[5] + _channelScratch[7])) / 2.4142f; }
            else { left = _channelScratch[0]; right = _channelScratch[1]; }
            destination[frame * 2] = left; destination[frame * 2 + 1] = right;
        }
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_pendingFrames > 0)
            try { _capture.ReleaseBuffer(_pendingFrames); } catch (COMException) { }
        try { _client.Stop(); } catch (COMException) { }
        _capture.Dispose();
        _client.Dispose();
        _event.Dispose();
        _device.Dispose();
    }
}
