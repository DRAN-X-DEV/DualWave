using System.Diagnostics;
using DualWave.Core.Abstractions;
using DualWave.Windows;
using DualWave.Windows.Wasapi;
using NAudio.CoreAudioApi;
using NAudio.Wave;

internal static class ProbeAudio
{
    /// <summary>Plain NAudio WasapiOut, device mix format, 440 Hz at −20 dBFS. No DualWave renderer involved.</summary>
    public static void WasapiOutBaseline(string endpointId, TimeSpan duration)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = enumerator.GetDevice(endpointId);
        if (device.State != DeviceState.Active) throw new InvalidOperationException($"Endpoint state is {device.State}, not Active.");
        var format = device.AudioClient.MixFormat;
        using var output = new WasapiOut(device, AudioClientShareMode.Shared, true, 200);
        output.Init(new SineWaveProvider(format, 440, .1f));
        output.Play();
        try { Thread.Sleep(duration); }
        finally { output.Stop(); }
    }

    /// <summary>Write a 1 kHz tone through an already-opened renderer (used by probe tone).</summary>
    public static void ToneThrough(IRenderEndpoint renderer, int seconds, float amplitude = .0630957f)
    {
        var rate = renderer.InputFormat.SampleRate > 0 ? renderer.InputFormat.SampleRate : 48_000;
        var blockFrames = Math.Max(1, rate / 100);
        var block = new float[blockFrames * 2];
        var timer = Stopwatch.StartNew(); long frame = 0;
        while (timer.Elapsed < TimeSpan.FromSeconds(seconds))
        {
            for (var i = 0; i < blockFrames; i++)
            {
                var sample = MathF.Sin(2 * MathF.PI * 1000 * (frame + i) / rate) * amplitude;
                block[2 * i] = block[2 * i + 1] = sample;
            }
            var offset = 0;
            while (offset < blockFrames && timer.Elapsed < TimeSpan.FromSeconds(seconds))
            {
                if (renderer.IsFaulted) throw new InvalidOperationException("Renderer faulted during the tone.", renderer.Fault);
                if (!renderer.TryWrite(block.AsSpan(offset * 2), blockFrames - offset, out var written)) { Thread.Sleep(1); continue; }
                offset += written;
            }
            frame += offset;
        }
    }

    public static (double Rms, double MaxGapMs, long Packets) Loopback(AudioEndpoint cable, int seconds)
    {
        using var keepAlive = new KeepAliveRenderer(cable); using var capture = new WasapiLoopbackSource(cable.Id);
        var buffer = new float[8192]; var timer = Stopwatch.StartNew(); var last = timer.Elapsed.TotalMilliseconds; var maxGap = 0.0; long packets = 0; double energy = 0; long samples = 0;
        while (timer.Elapsed.TotalSeconds < seconds)
        {
            if (!capture.TryRead(buffer, out var frames, out _)) continue;
            var now = timer.Elapsed.TotalMilliseconds; maxGap = Math.Max(maxGap, now - last); last = now; packets++;
            for (var i = 0; i < frames * 2; i++) { energy += buffer[i] * buffer[i]; samples++; }
        }
        return (samples == 0 ? 0 : Math.Sqrt(energy / samples), maxGap, packets);
    }

    public static async Task ToneAsync(IReadOnlyList<AudioEndpoint> endpoints, int seconds)
    {
        foreach (var endpoint in endpoints) await Task.Run(() => Tone(endpoint, 1));
        var tasks = endpoints.Select(endpoint => Task.Run(() => Tone(endpoint, seconds))).ToArray(); await Task.WhenAll(tasks);
    }

    private static void Tone(AudioEndpoint endpoint, int seconds)
    {
        try { ToneForDuration(endpoint, TimeSpan.FromSeconds(seconds), .0630957f); }
        catch (Exception ex) { throw new InvalidOperationException($"Tone test failed on {endpoint.Name}: {ex.Message} Stack: {ex.StackTrace}", ex); }
    }

    public static (bool Follows, double Ratio, double RmsAt100, double RmsAt50) VolumeSelfTest(AudioEndpoint cable)
    {
        using var volume = new VolumeSync(cable.Id); using var capture = new WasapiLoopbackSource(cable.Id);
        var original = volume.Volume; var muted = volume.Muted;
        try
        {
            var full = MeasureTone(cable, capture, volume, 1f); var half = MeasureTone(cable, capture, volume, .5f);
            var ratio = full <= 1e-9 ? 0 : half / full; return (ratio < .7, ratio, full, half);
        }
        finally { volume.Set(original, muted); }
    }

    private static double MeasureTone(AudioEndpoint cable, WasapiLoopbackSource capture, VolumeSync volume, float scalar)
    {
        volume.Set(scalar, false); Thread.Sleep(100); var renderTask = Task.Run(() => ToneForDuration(cable, TimeSpan.FromMilliseconds(300), .0316228f));
        var buffer = new float[8192]; var watch = Stopwatch.StartNew(); double energy = 0; long samples = 0;
        while (watch.Elapsed < TimeSpan.FromMilliseconds(600))
        {
            if (!capture.TryRead(buffer, out var frames, out _)) continue;
            for (var i = 0; i < frames * 2; i++) { energy += buffer[i] * buffer[i]; samples++; }
        }
        renderTask.GetAwaiter().GetResult(); return samples == 0 ? 0 : Math.Sqrt(energy / samples);
    }

    private static void ToneForDuration(AudioEndpoint endpoint, TimeSpan duration, float amplitude)
    {
        using var render = new WasapiRenderEndpoint(endpoint, 50);
        var blockFrames = Math.Max(1, endpoint.Format.SampleRate / 100); var block = new float[blockFrames * 2]; long frame = 0;
        var timer = Stopwatch.StartNew(); var writtenTotal = 0L;
        while (timer.Elapsed < duration)
        {
            for (var i = 0; i < blockFrames; i++) { var sample = MathF.Sin(2 * MathF.PI * 1000 * (frame + i) / endpoint.Format.SampleRate) * amplitude; block[2 * i] = sample; block[2 * i + 1] = sample; }
            var offset = 0;
            while (offset < blockFrames && timer.Elapsed < duration)
            {
                if (!render.TryWrite(block.AsSpan(offset * 2), blockFrames - offset, out var written)) continue;
                offset += written; writtenTotal += written;
            }
            frame += offset;
        }
        if (writtenTotal == 0) throw new InvalidOperationException($"No audio frames reached {endpoint.Name}.");
    }

    private sealed class SineWaveProvider(WaveFormat format, double frequency, float amplitude) : IWaveProvider
    {
        private readonly bool _float = IsFloat(format);
        private readonly int _bytesPerSample = format.BitsPerSample / 8;
        private long _frame;
        public WaveFormat WaveFormat { get; } = format;

        public int Read(byte[] buffer, int offset, int count)
        {
            var channels = WaveFormat.Channels;
            var bytesPerFrame = _bytesPerSample * channels;
            var frames = count / bytesPerFrame;
            for (var frame = 0; frame < frames; frame++)
            {
                var sample = (float)(Math.Sin(2 * Math.PI * frequency * (_frame + frame) / WaveFormat.SampleRate) * amplitude);
                for (var channel = 0; channel < channels; channel++)
                {
                    var position = offset + (frame * channels + channel) * _bytesPerSample;
                    WriteSample(buffer, position, sample);
                }
            }
            _frame += frames;
            return count;
        }

        private void WriteSample(byte[] buffer, int position, float sample)
        {
            if (_float && _bytesPerSample == 4) { BitConverter.TryWriteBytes(buffer.AsSpan(position, 4), sample); return; }
            if (_bytesPerSample == 2)
            {
                var value = (short)Math.Clamp((int)MathF.Round(sample * short.MaxValue), short.MinValue, short.MaxValue);
                buffer[position] = (byte)value; buffer[position + 1] = (byte)(value >> 8); return;
            }
            if (_bytesPerSample == 3)
            {
                var value = Math.Clamp((int)MathF.Round(sample * 8_388_607), -8_388_608, 8_388_607);
                buffer[position] = (byte)value; buffer[position + 1] = (byte)(value >> 8); buffer[position + 2] = (byte)(value >> 16); return;
            }
            if (_bytesPerSample == 4)
            {
                var value = (int)Math.Clamp((long)MathF.Round(sample * int.MaxValue), int.MinValue, int.MaxValue);
                buffer[position] = (byte)value; buffer[position + 1] = (byte)(value >> 8); buffer[position + 2] = (byte)(value >> 16); buffer[position + 3] = (byte)(value >> 24); return;
            }
            throw new NotSupportedException($"Unsupported baseline format: {WaveFormat}.");
        }

        private static bool IsFloat(WaveFormat format) =>
            format.Encoding == WaveFormatEncoding.IeeeFloat ||
            (format is WaveFormatExtensible extensible && extensible.SubFormat == new Guid("00000003-0000-0010-8000-00aa00389b71"));
    }
}
