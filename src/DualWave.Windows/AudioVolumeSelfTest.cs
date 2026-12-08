using System.Diagnostics;
using DualWave.Core.Abstractions;
using DualWave.Windows.Wasapi;

namespace DualWave.Windows;

public readonly record struct VolumeSelfTestResult(bool Follows, double Ratio, double RmsAt100, double RmsAt50);

/// <summary>
/// Plays a short tone through the virtual cable and measures the loopback RMS at 100 % and
/// 50 % cable volume. This is the same check exposed by <c>probe volume-selftest</c>.
/// </summary>
public static class AudioVolumeSelfTest
{
    public static VolumeSelfTestResult Run(AudioEndpoint cable)
    {
        using var volume = new VolumeSync(cable.Id);
        using var capture = new WasapiLoopbackSource(cable.Id);
        var original = volume.Volume;
        var muted = volume.Muted;
        try
        {
            var full = MeasureTone(cable, capture, volume, 1f);
            var half = MeasureTone(cable, capture, volume, .5f);
            var ratio = full <= 1e-9 ? 0 : half / full;
            return new VolumeSelfTestResult(ratio < .7, ratio, full, half);
        }
        finally
        {
            volume.Set(original, muted);
        }
    }

    private static double MeasureTone(AudioEndpoint cable, WasapiLoopbackSource capture, VolumeSync volume, float scalar)
    {
        volume.Set(scalar, false);
        Thread.Sleep(100);
        var renderTask = Task.Run(() => ToneForDuration(cable, TimeSpan.FromMilliseconds(300), .0316228f));
        var buffer = new float[8192];
        var watch = Stopwatch.StartNew();
        double energy = 0;
        long samples = 0;
        while (watch.Elapsed < TimeSpan.FromMilliseconds(600))
        {
            if (!capture.TryRead(buffer, out var frames, out _)) continue;
            for (var i = 0; i < frames * 2; i++)
            {
                energy += buffer[i] * buffer[i];
                samples++;
            }
        }
        renderTask.GetAwaiter().GetResult();
        return samples == 0 ? 0 : Math.Sqrt(energy / samples);
    }

    private static void ToneForDuration(AudioEndpoint endpoint, TimeSpan duration, float amplitude)
    {
        using var render = new WasapiRenderEndpoint(endpoint, 50);
        var blockFrames = Math.Max(1, endpoint.Format.SampleRate / 100);
        var block = new float[blockFrames * 2];
        long frame = 0;
        var timer = Stopwatch.StartNew();
        var writtenTotal = 0L;
        while (timer.Elapsed < duration)
        {
            for (var i = 0; i < blockFrames; i++)
            {
                var sample = MathF.Sin(2 * MathF.PI * 1000 * (frame + i) / endpoint.Format.SampleRate) * amplitude;
                block[2 * i] = sample;
                block[2 * i + 1] = sample;
            }
            var offset = 0;
            while (offset < blockFrames && timer.Elapsed < duration)
            {
                if (!render.TryWrite(block.AsSpan(offset * 2), blockFrames - offset, out var written)) continue;
                offset += written;
                writtenTotal += written;
            }
            frame += offset;
        }
        if (writtenTotal == 0) throw new InvalidOperationException($"No audio frames reached {endpoint.Name}.");
    }
}
