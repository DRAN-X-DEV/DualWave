using DualWave.Core.Dsp;
using DualWave.Core.Settings;

namespace DualWave.Core.Sync;

public sealed record NoiseBurst(int Seed, int SampleRate, double DurationMs, float[] Samples);

/// <summary>Two independent band-limited noise bursts for acoustic arrival-time measurement.</summary>
public static class NoiseBurstFactory
{
    public static NoiseBurst Create(int seed, int sampleRate, double durationMs = 250, double lowHz = 300, double highHz = 6000, double levelDb = -20)
    {
        var count = Math.Max(1, (int)(sampleRate * durationMs / 1000));
        var random = new Random(seed);
        var samples = new float[count];
        var hp1 = new Biquad(); var hp2 = new Biquad(); var lp1 = new Biquad(); var lp2 = new Biquad();
        hp1.SetHighPass(sampleRate, lowHz); hp2.SetHighPass(sampleRate, lowHz);
        lp1.SetLowPass(sampleRate, highHz); lp2.SetLowPass(sampleRate, highHz);
        double energy = 0;
        for (var i = 0; i < count; i++)
        {
            var white = (float)(random.NextDouble() * 2 - 1);
            var filtered = lp2.Process(lp1.Process(hp2.Process(hp1.Process(white))));
            samples[i] = filtered; energy += filtered * filtered;
        }
        var rms = Math.Sqrt(energy / count);
        var gain = rms > 1e-12 ? Math.Pow(10, levelDb / 20) / rms : 0;
        var edge = Math.Max(1, (int)(sampleRate * .010));
        for (var i = 0; i < count; i++)
        {
            var envelope = 1.0;
            if (i < edge) envelope = .5 - .5 * Math.Cos(Math.PI * i / edge);
            else if (i >= count - edge) envelope = .5 - .5 * Math.Cos(Math.PI * (count - 1 - i) / edge);
            samples[i] = (float)(samples[i] * gain * envelope);
        }
        return new NoiseBurst(seed, sampleRate, durationMs, samples);
    }
}

public readonly record struct BurstArrival(double LaptopMs, double BluetoothMs, double LaptopPeakRatio, double BluetoothPeakRatio,
    double LaptopNormalizedPeak, double BluetoothNormalizedPeak, bool Valid)
{
    public double DeltaMs => BluetoothMs - LaptopMs;
}

/// <summary>FFT cross-correlation of a microphone recording with the two burst templates.</summary>
public static class TwoBurstCalibrator
{
    public static BurstArrival Analyze(float[] recording, int sampleRate, NoiseBurst laptop, NoiseBurst bluetooth,
        double injectionOffsetMs = 0, double peakToMedianThreshold = 6)
    {
        var (laptopIndex, laptopRatio, laptopPeak) = FindPeak(recording, laptop.Samples);
        var (bluetoothIndex, bluetoothRatio, bluetoothPeak) = FindPeak(recording, bluetooth.Samples);
        var laptopMs = laptopIndex * 1000.0 / sampleRate - injectionOffsetMs;
        var bluetoothMs = bluetoothIndex * 1000.0 / sampleRate - injectionOffsetMs;
        var valid = laptopRatio >= peakToMedianThreshold && bluetoothRatio >= peakToMedianThreshold &&
                    laptopPeak >= .002 && bluetoothPeak >= .002 &&
                    laptopIndex >= 0 && bluetoothIndex >= 0;
        return new BurstArrival(laptopMs, bluetoothMs, laptopRatio, bluetoothRatio, laptopPeak, bluetoothPeak, valid);
    }

    private static (int Index, double Ratio, double NormalizedPeak) FindPeak(float[] recording, float[] template)
    {
        var size = Fft.NextPowerOfTwo(recording.Length + template.Length);
        var correlation = Fft.CrossCorrelate(recording, template, size);
        var peakIndex = 0; var peak = 0.0;
        for (var i = 0; i < correlation.Length; i++)
        {
            var value = Math.Abs(correlation[i]);
            if (value > peak) { peak = value; peakIndex = i; }
        }
        var magnitudes = new double[correlation.Length];
        for (var i = 0; i < correlation.Length; i++) magnitudes[i] = Math.Abs(correlation[i]);
        Array.Sort(magnitudes);
        var median = magnitudes[magnitudes.Length / 2];
        var ratio = median <= 1e-12 ? double.PositiveInfinity : peak / median;
        double templateEnergy = 0;
        foreach (var sample in template) templateEnergy += sample * sample;
        var normalized = templateEnergy <= 1e-12 ? 0 : peak / templateEnergy;
        return (peakIndex, ratio, normalized);
    }
}

/// <summary>Collects five runs, rejects weak peaks, and takes the median.</summary>
public sealed class CalibrationAccumulator
{
    private readonly List<BurstArrival> _runs = [];
    public int RequiredValidRuns { get; init; } = 3;
    public int MaxRuns { get; init; } = 5;
    public double ConsistencyToleranceMs { get; init; } = 20;
    public IReadOnlyList<BurstArrival> Runs => _runs;
    public bool Add(BurstArrival run) { if (_runs.Count < MaxRuns) _runs.Add(run); return _runs.Count >= MaxRuns; }
    public bool TryGetResult(out double laptopMs, out double bluetoothMs, out double deltaMs, out int validRuns)
    {
        var valid = _runs.Where(x => x.Valid).ToArray();
        if (valid.Length < RequiredValidRuns) { laptopMs = bluetoothMs = deltaMs = 0; validRuns = valid.Length; return false; }
        var medianDelta = Median(valid.Select(x => x.DeltaMs));
        var consistent = ConsistencyToleranceMs > 0
            ? valid.Where(x => Math.Abs(x.DeltaMs - medianDelta) <= ConsistencyToleranceMs).ToArray()
            : valid;
        validRuns = consistent.Length;
        if (consistent.Length < RequiredValidRuns) { laptopMs = bluetoothMs = deltaMs = 0; return false; }
        laptopMs = Median(consistent.Select(x => x.LaptopMs));
        bluetoothMs = Median(consistent.Select(x => x.BluetoothMs));
        deltaMs = Median(consistent.Select(x => x.DeltaMs));
        return true;
    }
    private static double Median(IEnumerable<double> values)
    {
        var array = values.OrderBy(x => x).ToArray();
        return array.Length == 0 ? 0 : array.Length % 2 == 1 ? array[array.Length / 2] : (array[array.Length / 2 - 1] + array[array.Length / 2]) / 2;
    }
}

public sealed record CalibrationOptions(
    int Runs = 5,
    int RequiredValidRuns = 3,
    double RecordMs = 2500,
    double PreRollMs = 250,
    double BurstDurationMs = 250,
    double BurstLowHz = 300,
    double BurstHighHz = 6000,
    double BurstLevelDb = -20,
    double GapMs = 250,
    double PeakToMedianThreshold = 6,
    double MaxLaptopDelayMs = 500,
    double ConsistencyToleranceMs = 20);

public sealed record CalibrationCapture(float[] Samples, int SampleRate, double InjectionOffsetMs);

public sealed record CalibrationProgress(int Run, int TotalRuns, bool Valid, double? DeltaMs,
    double LaptopMs = 0, double BluetoothMs = 0, double LaptopPeakRatio = 0, double BluetoothPeakRatio = 0,
    double LaptopNormalizedPeak = 0, double BluetoothNormalizedPeak = 0);

public sealed record CalibrationResult(
    double LaptopMs,
    double BluetoothMs,
    double DeltaMs,
    int ValidRuns,
    int TotalRuns,
    double RecommendedLaptopDelayMs,
    double RecommendedBluetoothDelayMs,
    IReadOnlyList<BurstArrival> Runs);

public sealed class CalibrationFailedException(string message, IReadOnlyList<BurstArrival> runs) : Exception(message)
{
    public IReadOnlyList<BurstArrival> Runs { get; } = runs;
}

/// <summary>
/// Runs the V2 two-burst measurement. Platform code supplies one recording per run; Core does the
/// burst generation, resampling, cross-correlation, validity checks, and median.
/// </summary>
public sealed class CalibrationSession
{
    private readonly CalibrationOptions _options;
    private readonly double _haasMs;
    private readonly int _burstRate;

    public CalibrationSession(int burstSampleRate, CalibrationOptions? options = null, double haasMs = 0)
    {
        _burstRate = burstSampleRate;
        _options = options ?? new CalibrationOptions();
        _haasMs = haasMs;
        LaptopBurst = NoiseBurstFactory.Create(11001, burstSampleRate, _options.BurstDurationMs,
            _options.BurstLowHz, _options.BurstHighHz, _options.BurstLevelDb);
        BluetoothBurst = NoiseBurstFactory.Create(22002, burstSampleRate, _options.BurstDurationMs,
            _options.BurstLowHz, _options.BurstHighHz, _options.BurstLevelDb);
    }

    public NoiseBurst LaptopBurst { get; }
    public NoiseBurst BluetoothBurst { get; }
    public CalibrationOptions Options => _options;

    public async Task<CalibrationResult> RunAsync(
        Func<NoiseBurst, NoiseBurst, CancellationToken, Task<CalibrationCapture>> capture,
        IProgress<CalibrationProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var accumulator = new CalibrationAccumulator
        {
            RequiredValidRuns = Math.Clamp(_options.RequiredValidRuns, 1, _options.Runs),
            MaxRuns = Math.Max(1, _options.Runs),
            ConsistencyToleranceMs = Math.Max(0, _options.ConsistencyToleranceMs)
        };
        for (var run = 1; run <= accumulator.MaxRuns; run++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var recorded = await capture(LaptopBurst, BluetoothBurst, cancellationToken).ConfigureAwait(false);
            var samples = recorded.SampleRate == _burstRate
                ? recorded.Samples
                : ResampleLinear(recorded.Samples, recorded.SampleRate, _burstRate);
            var arrival = TwoBurstCalibrator.Analyze(samples, _burstRate, LaptopBurst, BluetoothBurst,
                recorded.InjectionOffsetMs, _options.PeakToMedianThreshold);
            accumulator.Add(arrival);
            progress?.Report(new CalibrationProgress(run, accumulator.MaxRuns, arrival.Valid,
                arrival.Valid ? arrival.DeltaMs : null, arrival.LaptopMs, arrival.BluetoothMs,
                arrival.LaptopPeakRatio, arrival.BluetoothPeakRatio,
                arrival.LaptopNormalizedPeak, arrival.BluetoothNormalizedPeak));
            if (run < accumulator.MaxRuns && _options.GapMs > 0)
                await Task.Delay(TimeSpan.FromMilliseconds(_options.GapMs), cancellationToken).ConfigureAwait(false);
        }

        if (!accumulator.TryGetResult(out var laptopMs, out var bluetoothMs, out var deltaMs, out var validRuns))
            throw new CalibrationFailedException(
                $"Calibration failed: only {validRuns} of {accumulator.Runs.Count} runs had a usable burst peak (need {accumulator.RequiredValidRuns}).",
                accumulator.Runs);

        var (laptopDelay, bluetoothDelay) = LatencyAligner.FromDelta(deltaMs, _haasMs,
            maxDelayMs: _options.MaxLaptopDelayMs);
        return new CalibrationResult(laptopMs, bluetoothMs, deltaMs, validRuns, accumulator.Runs.Count,
            laptopDelay, bluetoothDelay, accumulator.Runs);
    }

    private static float[] ResampleLinear(float[] input, int fromRate, int toRate)
    {
        if (fromRate == toRate || input.Length == 0) return input;
        var length = Math.Max(1, (int)Math.Round(input.Length * (double)toRate / fromRate));
        var output = new float[length];
        for (var i = 0; i < length; i++)
        {
            var position = i * (double)fromRate / toRate;
            var left = (int)position;
            var right = Math.Min(input.Length - 1, left + 1);
            var fraction = position - left;
            output[i] = (float)(input[left] * (1 - fraction) + input[right] * fraction);
        }
        return output;
    }
}

public static class CalibrationSettings
{
    /// <summary>Stores measured arrival times for speaker alignment and the slowest audio path.</summary>
    public static void Apply(AppSettings settings, CalibrationResult result)
    {
        var laptop = settings.Outputs.FindIndex(x => x.Slot.Equals("Laptop", StringComparison.OrdinalIgnoreCase));
        var bluetooth = settings.Outputs.FindIndex(x => x.Slot.Equals("Bluetooth", StringComparison.OrdinalIgnoreCase));
        if (laptop >= 0) settings.Outputs[laptop] = settings.Outputs[laptop] with { MeasuredLatencyMs = result.LaptopMs };
        if (bluetooth >= 0) settings.Outputs[bluetooth] = settings.Outputs[bluetooth] with { MeasuredLatencyMs = result.BluetoothMs };
        settings.MeasuredAvLagMs = Math.Max(result.LaptopMs, result.BluetoothMs);
    }
}
