using DualWave.Core.Dsp;
using DualWave.Windows.Wasapi;

namespace DualWave.Windows.Calibration;

/// <summary>Measures relative speaker/room response at five bands using the laptop microphone.</summary>
public sealed class MicrophoneEqCalibrator(WindowsAudioEngine engine)
{
    private static readonly double[] Frequencies = [80, 250, 800, 2500, 8000];

    public async Task<(double[] GainsDb, string Microphone)> RunAsync(int outputIndex, CancellationToken token)
    {
        if (outputIndex is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(outputIndex));
        if (!engine.BothRunning) throw new InvalidOperationException("Connect both speakers before speaker EQ calibration.");

        const double targetRms = .0630957; // -24 dBFS
        const int durationMs = 2400;
        var source = CreatePinkNoise(engine.SampleRate * durationMs / 1000, engine.SampleRate, targetRms);
        var silence = new float[source.Length];
        using var mic = MicrophoneRecorder.OpenLaptopMicrophone();
        mic.Start();
        await Task.Delay(250, token).ConfigureAwait(false);
        engine.BeginCalibration(outputIndex == 0 ? source : silence, outputIndex == 1 ? source : silence);
        long burstTick;
        try
        {
            await Task.Delay(durationMs, token).ConfigureAwait(false);
            burstTick = engine.CalibrationStartedMs;
        }
        finally { engine.EndCalibration(); }

        var (recorded, startedTick) = mic.Stop();
        var offsetMs = burstTick > 0 && startedTick > 0 ? Math.Max(0, burstTick - startedTick) : 250;
        var sourceStart = engine.SampleRate * 350 / 1000;
        var useMs = 1700;
        var micStart = (int)((offsetMs + 350) * mic.SampleRate / 1000.0);
        var sourceLength = Math.Min(engine.SampleRate * useMs / 1000, source.Length - sourceStart);
        var micLength = Math.Min(mic.SampleRate * useMs / 1000, recorded.Length - micStart);
        if (sourceLength < engine.SampleRate || micLength < mic.SampleRate)
            throw new InvalidOperationException("The laptop microphone did not capture enough calibration audio. Try again in a quiet room.");

        var sourceLevels = MeasureBands(source.AsSpan(sourceStart, sourceLength), engine.SampleRate);
        var micLevels = MeasureBands(recorded.AsSpan(micStart, micLength), mic.SampleRate);
        var differences = new double[5];
        for (var i = 0; i < differences.Length; i++) differences[i] = micLevels[i] - sourceLevels[i];
        var target = differences.Average();
        return (differences.Select(x => Math.Clamp(target - x, -6, 6)).ToArray(), mic.DeviceName);
    }

    public static double[] MeasureBands(ReadOnlySpan<float> samples, int sampleRate)
    {
        var levels = new double[Frequencies.Length];
        for (var band = 0; band < Frequencies.Length; band++)
        {
            var low = new Biquad(); var high = new Biquad();
            low.SetHighPass(sampleRate, Math.Max(20, Frequencies[band] / Math.Sqrt(2)));
            high.SetLowPass(sampleRate, Math.Min(sampleRate * .48, Frequencies[band] * Math.Sqrt(2)));
            double energy = 0;
            for (var i = 0; i < samples.Length; i++)
            {
                var filtered = high.Process(low.Process(samples[i]));
                energy += filtered * filtered;
            }
            var rms = Math.Sqrt(energy / samples.Length);
            levels[band] = rms <= 1e-9 ? -180 : 20 * Math.Log10(rms);
        }
        return levels;
    }

    private static float[] CreatePinkNoise(int count, int rate, double targetRms)
    {
        var pink = new float[count];
        var random = new Random(21983);
        double b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0, b5 = 0, b6 = 0, energy = 0;
        for (var i = 0; i < count; i++)
        {
            var white = random.NextDouble() * 2 - 1;
            b0 = .99886 * b0 + white * .0555179; b1 = .99332 * b1 + white * .0750759;
            b2 = .969 * b2 + white * .153852; b3 = .8665 * b3 + white * .3104856;
            b4 = .55 * b4 + white * .5329522; b5 = -.7616 * b5 - white * .016898;
            var sample = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + white * .5362) * .11;
            b6 = white * .115926;
            pink[i] = (float)sample;
            energy += sample * sample;
        }
        var scale = targetRms / Math.Sqrt(energy / count);
        for (var i = 0; i < count; i++) pink[i] *= (float)scale;
        return pink;
    }
}
