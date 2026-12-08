using System.Diagnostics;
using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Windows;
using DualWave.Windows.Wasapi;

internal static class ProbeRoute
{
    public static string Run(AudioEndpoint cable, AudioEndpoint[] outputs, IDefaultDeviceService defaults, int minutes, string preset,
        ProbeReport report, bool bluetoothStress, TuningConfig tuning, Action<RenderAttempt>? onAttempt = null)
    {
        var settingsPath = Path.Combine(DualWave.Core.Settings.ProductPaths.DataDirectory, "settings.json");
        var store = new SettingsStore(settingsPath);
        var settings = store.Load();
        var routing = RoutingConfig.FromSettings(settings, tuning, preset);
        var cacheLock = new object();

        var original = defaults.GetDefaults();
        var attemptedSwitch = false;
        string? switchError = null;
        WindowsAudioEngine? engine = null;
        VolumeSync? volume = null;
        var cancel = false;
        ConsoleCancelEventHandler handler = (_, e) => { e.Cancel = true; cancel = true; };
        Console.CancelKeyPress += handler;
        try
        {
            attemptedSwitch = true;
            if (!defaults.SetDefault(cable.Id, out switchError)) return $"WARN: could not set virtual cable as default: {switchError}";
            var latencyMs = tuning.LatencyProfiles.TryGetValue("Balanced", out var profile) ? profile.BufferMs : 50;
            try { volume = new VolumeSync(cable.Id); } catch (Exception ex) { Console.WriteLine($"WARN: endpoint volume unavailable: {ex.Message}"); }
            engine = new WindowsAudioEngine(cable, outputs, routing, rendererFactory: RendererFactory.Create(tuning), latencyMs: latencyMs,
                smokeTestSeconds: tuning.SmokeTestSeconds, openRetries: tuning.OpenRetries, retryWaitMs: tuning.RetryWaitMs, onAttempt: onAttempt,
                onStrategy: (slot, strategy) => CacheStrategy(store, settings, outputs[slot], slot, strategy, cacheLock),
                enableNotifications: true);
            engine.Start();
            if (volume is not null) engine.SetCaptureVolume(volume.Volume, volume.Muted);
            Console.WriteLine($"Preset={preset}; roles laptop={engine.CurrentPlan.Laptop?.Role} bluetooth={engine.CurrentPlan.Bluetooth?.Role}; " +
                              $"delays laptop={engine.CurrentPlan.Laptop?.DelayMs:F0} ms bluetooth={engine.CurrentPlan.Bluetooth?.DelayMs:F0} ms");
            report.Metrics["laptopDelayMs"] = engine.CurrentPlan.Laptop?.DelayMs ?? 0;
            report.Metrics["bluetoothDelayMs"] = engine.CurrentPlan.Bluetooth?.DelayMs ?? 0;
            report.Metrics["estimatedAvLagMs"] = engine.EstimateAvLagMs();
            var watch = Stopwatch.StartNew();
            var next = TimeSpan.Zero;
            while (!cancel && watch.Elapsed < TimeSpan.FromMinutes(minutes))
            {
                Thread.Sleep(100);
                if (volume is not null) engine.SetCaptureVolume(volume.Volume, volume.Muted);
                if (watch.Elapsed >= next) { PrintMetrics(engine); next = watch.Elapsed + TimeSpan.FromSeconds(10); }
            }
            var elapsedMinutes = Math.Max(watch.Elapsed.TotalMinutes, 1e-6);
            var final = engine.GetDiagnostics();
            foreach (var path in final)
            {
                report.Metrics[$"{path.Endpoint}.fifoFillMs"] = path.FifoFillMs;
                report.Metrics[$"{path.Endpoint}.driftPpm"] = path.DriftPpm;
                report.Metrics[$"{path.Endpoint}.xruns"] = path.Xruns;
                report.Metrics[$"{path.Endpoint}.resyncs"] = path.Resyncs;
                report.Metrics[$"{path.Endpoint}.strategy"] = path.Strategy;
                report.Metrics[$"{path.Endpoint}.reconnects"] = path.Reconnects;
            }
            report.Metrics["captureGaps"] = engine.CaptureGaps;
            var laptop = final[0];
            var bluetooth = final[1];

            if (bluetoothStress)
            {
                if (bluetooth.State != "Running" || bluetooth.Strategy == 0)
                    return $"FAIL: Bluetooth output did not stay running ({bluetooth.State}); {bluetooth.LastError ?? "no renderer"}";
                var xrunsPerMinute = bluetooth.Xruns / elapsedMinutes;
                report.Metrics["bluetoothXrunsPerMinute"] = xrunsPerMinute;
                var limits = tuning.BluetoothStress;
                if (bluetooth.Reconnects > 0)
                    return $"WARN: Bluetooth reconnected {bluetooth.Reconnects} time(s); {xrunsPerMinute:F2} xruns per minute";
                if (xrunsPerMinute < limits.WarnXrunsPerMin) return $"PASS: Bluetooth output reported {xrunsPerMinute:F2} xruns per minute";
                if (xrunsPerMinute < limits.FailXrunsPerMin) return $"WARN: Bluetooth output reported {xrunsPerMinute:F2} xruns per minute; use the Stable profile";
                return $"FAIL: Bluetooth output reported {xrunsPerMinute:F2} xruns per minute; run one Bluetooth speaker at a time";
            }

            var reconnects = final.Sum(x => x.Reconnects);
            var bothRunning = laptop.State == "Running" && bluetooth.State == "Running";
            if (!bothRunning)
                return $"WARN: routing ran in degraded mode (laptop={laptop.State}, bluetooth={bluetooth.State}: {bluetooth.LastError ?? "not running"})";
            if (reconnects > 0 || final.Any(x => x.Xruns > 0))
                return $"WARN: routing ran; reconnects={reconnects}, xruns laptop={laptop.Xruns} bluetooth={bluetooth.Xruns}";
            return "PASS: two-output routing completed without reconnects or reported underruns";
        }
        catch (Exception ex) { return "FAIL: " + ex.Message; }
        finally
        {
            engine?.Dispose();
            volume?.Dispose();
            Console.CancelKeyPress -= handler;
            if (attemptedSwitch && !defaults.Restore(original, out var restoreError)) report.Verdicts["default-restore"] = "FAIL: " + restoreError;
        }
    }

    private static void CacheStrategy(SettingsStore store, AppSettings settings, AudioEndpoint endpoint, int slot, int strategy, object cacheLock)
    {
        try
        {
            lock (cacheLock)
            {
                if (slot < 0 || slot >= settings.Outputs.Count) return;
                var current = settings.Outputs[slot];
                if (current.Strategy == strategy && current.EndpointId == endpoint.Id) return;
                settings.Outputs[slot] = current with { EndpointId = endpoint.Id, Strategy = strategy };
                store.Save(settings);
                Console.WriteLine($"Cached strategy S{strategy} for {endpoint.Name}");
            }
        }
        catch (Exception ex) { Console.WriteLine($"WARN: could not cache strategy: {ex.Message}"); }
    }

    private static void PrintMetrics(WindowsAudioEngine engine)
    {
        foreach (var path in engine.GetDiagnostics())
            Console.WriteLine($"{path.Endpoint}: state={path.State}, FIFO {path.FifoFillMs:F1} ms, drift {path.DriftPpm:F0} ppm, " +
                              $"xruns {path.Xruns}, resyncs {path.Resyncs}, reconnects {path.Reconnects}, strategy S{path.Strategy}");
    }
}
