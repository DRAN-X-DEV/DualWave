using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using NAudio.Wave;

namespace DualWave.Windows.Wasapi;

/// <summary>S5 fallback: MME/WaveOutEvent to the same physical device, 48 kHz 16-bit stereo.</summary>
public sealed class WaveOutEventRenderer : IRenderEndpoint
{
    private readonly WaveOutEvent _output;
    private readonly BufferedWaveProvider _buffer;
    private readonly byte[] _bytes = new byte[4096 * 4];
    private Exception? _fault;
    private int _disposed;

    public WaveOutEventRenderer(AudioEndpoint endpoint, int latencyMs)
    {
        Endpoint = endpoint;
        var deviceNumber = FindDeviceNumber(endpoint.Name)
            ?? throw new RenderOpenException("open", $"No MME device matched '{endpoint.Name}'; refusing to fall back to the default device.");
        var format = new WaveFormat(48_000, 16, 2);
        _buffer = new BufferedWaveProvider(format)
        {
            BufferDuration = TimeSpan.FromMilliseconds(300),
            DiscardOnBufferOverflow = false,
            ReadFully = true
        };
        _output = new WaveOutEvent
        {
            DeviceNumber = deviceNumber,
            DesiredLatency = Math.Max(100, latencyMs)
        };
        _output.PlaybackStopped += OnPlaybackStopped;
        try
        {
            _output.Init(_buffer);
            Prime();
            _output.Play();
        }
        catch
        {
            _output.PlaybackStopped -= OnPlaybackStopped;
            _output.Dispose();
            throw;
        }
    }

    public AudioEndpoint Endpoint { get; }
    public AudioFormat InputFormat => new(48_000, 2);
    public bool IsFaulted => Volatile.Read(ref _fault) is not null;
    public Exception? Fault => Volatile.Read(ref _fault);

    public bool TryWrite(ReadOnlySpan<float> interleavedStereo, int frames, out int writtenFrames)
    {
        writtenFrames = 0;
        if (frames < 0 || frames * 2 > interleavedStereo.Length) throw new ArgumentOutOfRangeException(nameof(frames));
        if (IsFaulted) return false;
        frames = Math.Min(frames, 4096);
        var bytes = frames * 4;
        if (_buffer.BufferedBytes + bytes > _buffer.BufferLength) return false;
        var destination = _bytes.AsSpan(0, bytes);
        for (var sample = 0; sample < frames * 2; sample++)
        {
            var value = (short)Math.Clamp((int)MathF.Round(interleavedStereo[sample] * short.MaxValue), short.MinValue, short.MaxValue);
            destination[sample * 2] = (byte)value;
            destination[sample * 2 + 1] = (byte)(value >> 8);
        }
        _buffer.AddSamples(_bytes, 0, bytes);
        writtenFrames = frames;
        return true;
    }

    public void Flush() => Prime();

    private void Prime()
    {
        var missing = _buffer.BufferLength - _buffer.BufferedBytes;
        if (missing > 0) _buffer.AddSamples(new byte[missing], 0, missing);
    }

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null) Volatile.Write(ref _fault, e.Exception);
    }

    private static int? FindDeviceNumber(string friendlyName)
    {
        try
        {
            for (var index = 0; index < WaveOut.DeviceCount; index++)
            {
                var name = WaveOut.GetCapabilities(index).ProductName;
                if (string.IsNullOrWhiteSpace(name)) continue;
                if (name.Contains(friendlyName, StringComparison.OrdinalIgnoreCase) ||
                    friendlyName.Contains(name, StringComparison.OrdinalIgnoreCase)) return index;
            }
        }
        catch (Exception) { }
        return null;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _output.PlaybackStopped -= OnPlaybackStopped;
        try { _output.Stop(); } catch (Exception) { }
        _output.Dispose();
    }
}
