using System.Runtime.InteropServices;
using DualWave.Core.Abstractions;
using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace DualWave.Windows.Wasapi;

public sealed class WasapiRenderEndpoint : IRenderEndpoint
{
    private readonly MMDevice _device; private readonly AudioClient _client; private readonly AudioRenderClient _render;
    private readonly EventWaitHandle _event; private readonly WaveFormat _format; private readonly int _bytesPerSample; private readonly bool _isFloat;
    public WasapiRenderEndpoint(AudioEndpoint endpoint, int bufferMs = 50)
    {
        Endpoint = endpoint; var enumerator = new MMDeviceEnumerator(); _device = enumerator.GetDevice(endpoint.Id); enumerator.Dispose(); _client = _device.AudioClient;
        _format = _client.MixFormat; _bytesPerSample = _format.BitsPerSample / 8;
        var extensible = _format as WaveFormatExtensible;
        var isFloat = _format.Encoding == WaveFormatEncoding.IeeeFloat || extensible?.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71");
        _isFloat = isFloat;
        var isPcm = _format.Encoding == WaveFormatEncoding.Pcm || extensible?.SubFormat == new Guid("00000001-0000-0010-8000-00aa00389b71");
        if (!(isFloat && _format.BitsPerSample == 32) && !(isPcm && _format.BitsPerSample is 16 or 24)) throw new NotSupportedException($"Unsupported render format: {_format}.");
        _client.Initialize(AudioClientShareMode.Shared, AudioClientStreamFlags.EventCallback, bufferMs * 10_000L, 0, _format, Guid.Empty);
        _event = new EventWaitHandle(false, EventResetMode.AutoReset); _client.SetEventHandle(_event.SafeWaitHandle.DangerousGetHandle()); _render = _client.AudioRenderClient; _client.Start();
    }
    public AudioEndpoint Endpoint { get; }
    public bool TryWrite(ReadOnlySpan<float> stereo, int frames, out int writtenFrames)
    {
        writtenFrames = 0;
        if (frames < 0 || frames * 2 > stereo.Length) throw new ArgumentOutOfRangeException(nameof(frames));
        if (!_event.WaitOne(2000)) return false; var available = _client.BufferSize - _client.CurrentPadding; if (available <= 0) return true;
        frames = Math.Min(frames, available); var destination = _render.GetBuffer(frames); var channels = _format.Channels;
        for (var frame = 0; frame < frames; frame++) for (var channel = 0; channel < channels; channel++)
            {
                var value = channel switch { 0 => stereo[frame * 2], 1 => stereo[frame * 2 + 1], _ => 0 };
                var offset = (frame * channels + channel) * _bytesPerSample;
                if (_isFloat) Marshal.WriteInt32(destination, offset, BitConverter.SingleToInt32Bits(value));
                else if (_bytesPerSample == 2) Marshal.WriteInt16(destination, offset, (short)Math.Clamp((int)MathF.Round(value * 32767), short.MinValue, short.MaxValue));
                else { var sample = Math.Clamp((int)MathF.Round(value * 8388607), -8388608, 8388607); Marshal.WriteByte(destination, offset, (byte)sample); Marshal.WriteByte(destination, offset + 1, (byte)(sample >> 8)); Marshal.WriteByte(destination, offset + 2, (byte)(sample >> 16)); }
            }
        _render.ReleaseBuffer(frames, AudioClientBufferFlags.None); writtenFrames = frames; return true;
    }
    public void Dispose() { try { _client.Stop(); } catch { } _event.Dispose(); _render.Dispose(); _client.Dispose(); _device.Dispose(); }
}
