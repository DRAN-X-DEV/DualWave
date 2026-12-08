using System.Runtime.InteropServices;
using DualWave.Core.Abstractions;
using DualWave.Core.Buffers;
using DualWave.Core.Engine;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace DualWave.Windows.Wasapi;

/// <summary>
/// Default v2 renderer: NAudio <see cref="WasapiOut"/> in shared mode, fed by our JitterFifo.
/// WasapiOut already requests AutoConvertPcm and SrcDefaultQuality for shared streams.
/// </summary>
public sealed class WasapiOutRenderer : IRenderEndpoint
{
    private readonly MMDevice _device;
    private readonly WasapiOut _output;
    private readonly RenderSampleProvider _provider;
    private readonly WaveFormat _providerFormat;
    private Exception? _fault;
    private int _disposed;

    public WasapiOutRenderer(AudioEndpoint endpoint, RenderStrategy strategy, int latencyMs)
    {
        Endpoint = endpoint;
        Strategy = strategy;
        using var enumerator = new MMDeviceEnumerator();
        MMDevice? device = null;
        WasapiOut? output = null;
        RenderSampleProvider? provider = null;
        WaveFormat? providerFormat = null;
        try
        {
            device = enumerator.GetDevice(endpoint.Id);
            if (device.State != DeviceState.Active)
            {
                var state = device.State;
                throw new RenderOpenException("open", $"Endpoint {endpoint.Name} is {state}, not Active.",
                    new COMException("Endpoint is not active.", unchecked((int)RenderErrors.DeviceInvalidated)));
            }

            var mix = device.AudioClient.MixFormat;
            var rate = strategy == RenderStrategy.WasapiOutAutoConvert48k ? 48_000 : mix.SampleRate;
            var channels = strategy == RenderStrategy.WasapiOutAutoConvert48k ? 2 : Math.Clamp(mix.Channels, 1, 8);
            providerFormat = WaveFormat.CreateIeeeFloatWaveFormat(rate, channels);
            var providerMs = Math.Clamp(latencyMs, 50, 500);
            provider = new RenderSampleProvider(providerFormat, rate * providerMs / 1000, rate * providerMs / 1000);
            provider.Prime();
            var useEventSync = strategy != RenderStrategy.WasapiOutTimer200;
            output = new WasapiOut(device, AudioClientShareMode.Shared, useEventSync,
                strategy == RenderStrategy.WasapiOutEventProfile ? Math.Max(20, latencyMs) : 200);
            output.PlaybackStopped += OnPlaybackStopped;
            output.Init(new SampleToWaveProvider(provider));
            output.Play();

            _device = device; _output = output; _provider = provider; _providerFormat = providerFormat;
        }
        catch
        {
            if (output is not null)
            {
                output.PlaybackStopped -= OnPlaybackStopped;
                try { output.Stop(); } catch (Exception) { }
                output.Dispose();
            }
            device?.Dispose();
            throw;
        }
    }

    public AudioEndpoint Endpoint { get; }
    public RenderStrategy Strategy { get; }
    public AudioFormat InputFormat => new(_providerFormat.SampleRate, _providerFormat.Channels);
    public bool IsFaulted => Volatile.Read(ref _fault) is not null;
    public Exception? Fault => Volatile.Read(ref _fault);
    public long Underruns => _provider.Underruns;
    public double EstimatedQueueMs => _provider.TargetFrames * 1000.0 / _providerFormat.SampleRate;

    public bool TryWrite(ReadOnlySpan<float> interleavedStereo, int frames, out int writtenFrames)
    {
        writtenFrames = 0;
        if (frames < 0 || frames * 2 > interleavedStereo.Length) throw new ArgumentOutOfRangeException(nameof(frames));
        if (IsFaulted) return false;
        writtenFrames = _provider.Write(interleavedStereo, frames);
        return writtenFrames > 0;
    }

    public void Flush() => _provider.Prime();

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception is not null) Volatile.Write(ref _fault, e.Exception);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _output.PlaybackStopped -= OnPlaybackStopped;
        try { _output.Stop(); } catch (Exception) { }
        _output.Dispose();
        _device.Dispose();
    }

    private sealed class RenderSampleProvider : ISampleProvider
    {
        private readonly JitterFifo _fifo;
        private readonly WaveFormat _waveFormat;
        private readonly float[] _stereo = new float[8192];
        private readonly int _targetFrames;
        private long _underruns;

        public RenderSampleProvider(WaveFormat waveFormat, int capacityFrames, int targetFrames)
        {
            _waveFormat = waveFormat;
            _fifo = new JitterFifo(Math.Max(1024, capacityFrames));
            _targetFrames = Math.Max(1, targetFrames);
        }

        public WaveFormat WaveFormat => _waveFormat;
        public long Underruns => Interlocked.Read(ref _underruns);
        public int TargetFrames => _targetFrames;

        public int Write(ReadOnlySpan<float> stereo, int frames)
        {
            if (frames <= 0) return 0;
            return _fifo.Write(stereo[..(frames * 2)], dropOldest: false);
        }

        /// <summary>Fill the provider to its pacing target with silence. Never returns a partial read to WasapiOut.</summary>
        public void Prime()
        {
            var missing = _targetFrames - _fifo.FillFrames;
            if (missing <= 0) return;
            _fifo.Write(new float[missing * 2]);
        }

        public void Clear() => _fifo.Clear();

        public int Read(float[] buffer, int offset, int count)
        {
            var channels = _waveFormat.Channels;
            var framesRequested = count / channels;
            var framesRead = 0;
            while (framesRead < framesRequested)
            {
                var want = Math.Min(framesRequested - framesRead, _stereo.Length / 2);
                var got = _fifo.Read(_stereo.AsSpan(0, want * 2));
                if (got == 0) break;
                WriteFrames(buffer, offset + framesRead * channels, _stereo, got, channels);
                framesRead += got;
            }
            if (framesRead < framesRequested)
            {
                Array.Clear(buffer, offset + framesRead * channels, (framesRequested - framesRead) * channels);
                Interlocked.Increment(ref _underruns);
            }
            return count;
        }

        private static void WriteFrames(float[] destination, int offset, float[] stereo, int frames, int channels)
        {
            if (channels == 1)
            {
                for (var frame = 0; frame < frames; frame++) destination[offset + frame] = (stereo[frame * 2] + stereo[frame * 2 + 1]) * .5f;
                return;
            }
            for (var frame = 0; frame < frames; frame++)
            {
                var target = offset + frame * channels;
                destination[target] = stereo[frame * 2];
                destination[target + 1] = stereo[frame * 2 + 1];
                for (var channel = 2; channel < channels; channel++) destination[target + channel] = 0;
            }
        }
    }
}
