using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Core.Sync;
using DualWave.Windows;
using DualWave.Windows.Calibration;
using DualWave.Windows.Wasapi;

internal static class ProbeCalibration
{
    private static string SettingsPath() => Path.Combine(DualWave.Core.Settings.ProductPaths.DataDirectory, "settings.json");

    public static string Run(AudioEndpoint cable, AudioEndpoint[] outputs, IDefaultDeviceService defaults, TuningConfig tuning,
        string preset, ProbeReport report, Action<RenderAttempt>? onAttempt = null)
    {
        var store = new SettingsStore(SettingsPath());
        var settings = store.Load();
        var routing = RoutingConfig.FromSettings(settings, tuning, preset);
        var original = defaults.GetDefaults();
        var switched = false;
        WindowsAudioEngine? engine = null;
        try
        {
            if (!defaults.SetDefault(cable.Id, out var switchError)) return $"WARN: could not set virtual cable as default: {switchError}";
            switched = true;
            engine = new WindowsAudioEngine(cable, outputs, routing, rendererFactory: RendererFactory.Create(tuning),
                latencyMs: (int)Math.Round(routing.LatencyProfileBufferMs), smokeTestSeconds: tuning.SmokeTestSeconds,
                openRetries: tuning.OpenRetries, retryWaitMs: tuning.RetryWaitMs, onAttempt: onAttempt,
                enableNotifications: false);
            engine.Start();
            Thread.Sleep(700);
            var runner = new CalibrationRunner(engine);
            Console.WriteLine($"Calibrating two outputs with the laptop microphone; preset={preset}.");
            var result = runner.RunAsync(tuning, preset, routing.SurroundIntensityPct, new ConsoleProgress()).GetAwaiter().GetResult();
            CalibrationSettings.Apply(settings, result);
            store.Save(settings);
            engine.UpdateRouting(RoutingConfig.FromSettings(settings, tuning, preset));

            report.Metrics["calibrationLaptopMs"] = result.LaptopMs;
            report.Metrics["calibrationBluetoothMs"] = result.BluetoothMs;
            report.Metrics["calibrationDeltaMs"] = result.DeltaMs;
            report.Metrics["calibrationValidRuns"] = result.ValidRuns;
            report.Metrics["calibrationLaptopDelayMs"] = result.RecommendedLaptopDelayMs;
            report.Metrics["calibrationBluetoothDelayMs"] = result.RecommendedBluetoothDelayMs;
            Console.WriteLine($"T_laptop={result.LaptopMs:F1} ms, T_bt={result.BluetoothMs:F1} ms, delta={result.DeltaMs:F1} ms " +
                              $"({result.ValidRuns}/{result.TotalRuns} valid).");
            Console.WriteLine($"Recommended delays: laptop={result.RecommendedLaptopDelayMs:F1} ms, bluetooth={result.RecommendedBluetoothDelayMs:F1} ms.");
            Console.WriteLine($"Saved measuredLatencyMs to {SettingsPath()}.");
            Console.WriteLine(AvLagEstimator.Describe(engine.EstimateAvLagMs()));
            return $"PASS: two-burst calibration {result.ValidRuns}/{result.TotalRuns} valid, delta={result.DeltaMs:F1} ms";
        }
        catch (CalibrationFailedException ex)
        {
            Console.WriteLine(ex.Message);
            return "FAIL: " + ex.Message;
        }
        catch (Exception ex)
        {
            return $"FAIL: calibration threw 0x{ex.HResult:X8}: {ex.Message}";
        }
        finally
        {
            engine?.Dispose();
            if (switched && !defaults.Restore(original, out var restoreError)) report.Verdicts["default-restore"] = "FAIL: " + restoreError;
        }
    }

    public static string RunAvLag(AudioEndpoint cable, AudioEndpoint[] outputs, IDefaultDeviceService defaults, TuningConfig tuning,
        string preset, ProbeReport report, Action<RenderAttempt>? onAttempt = null)
    {
        var store = new SettingsStore(SettingsPath());
        var settings = store.Load();
        var routing = RoutingConfig.FromSettings(settings, tuning, preset);
        var original = defaults.GetDefaults();
        var switched = false;
        WindowsAudioEngine? engine = null;
        try
        {
            if (!defaults.SetDefault(cable.Id, out var switchError)) return $"WARN: could not set virtual cable as default: {switchError}";
            switched = true;
            engine = new WindowsAudioEngine(cable, outputs, routing, rendererFactory: RendererFactory.Create(tuning),
                latencyMs: (int)Math.Round(routing.LatencyProfileBufferMs), smokeTestSeconds: tuning.SmokeTestSeconds,
                openRetries: tuning.OpenRetries, retryWaitMs: tuning.RetryWaitMs, onAttempt: onAttempt,
                enableNotifications: false);
            engine.Start();
            Thread.Sleep(700);
            var lag = engine.EstimateAvLagMs();
            report.Metrics["estimatedAvLagMs"] = lag;
            Console.WriteLine(AvLagEstimator.Describe(lag));
            return $"PASS: estimated A/V lag {lag:F0} ms";
        }
        catch (Exception ex)
        {
            return $"FAIL: A/V lag estimate threw 0x{ex.HResult:X8}: {ex.Message}";
        }
        finally
        {
            engine?.Dispose();
            if (switched && !defaults.Restore(original, out var restoreError)) report.Verdicts["default-restore"] = "FAIL: " + restoreError;
        }
    }

    private sealed class ConsoleProgress : IProgress<CalibrationProgress>
    {
        public void Report(CalibrationProgress value) =>
            Console.WriteLine(value.Valid
                ? $"  run {value.Run}/{value.TotalRuns}: laptop {value.LaptopMs:F1} ms (peak x{value.LaptopPeakRatio:F0}, norm {value.LaptopNormalizedPeak:F2}), " +
                  $"bluetooth {value.BluetoothMs:F1} ms (peak x{value.BluetoothPeakRatio:F0}, norm {value.BluetoothNormalizedPeak:F2}), delta {value.DeltaMs:F1} ms"
                : $"  run {value.Run}/{value.TotalRuns}: rejected (laptop {value.LaptopMs:F1} ms x{value.LaptopPeakRatio:F0}, bluetooth {value.BluetoothMs:F1} ms x{value.BluetoothPeakRatio:F0})");
    }
}
