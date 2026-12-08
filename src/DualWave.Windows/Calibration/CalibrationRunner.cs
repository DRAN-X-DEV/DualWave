using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Core.Sync;
using DualWave.Windows.Wasapi;

namespace DualWave.Windows.Calibration;

/// <summary>Drives the Core calibration session with the laptop microphone and the live engine.</summary>
public sealed class CalibrationRunner(WindowsAudioEngine engine)
{
    public async Task<CalibrationResult> RunAsync(TuningConfig tuning, string preset, double surroundIntensityPct = 100,
        IProgress<CalibrationProgress>? progress = null, CancellationToken cancellationToken = default)
    {
        if (!engine.BothRunning)
            throw new InvalidOperationException("Both outputs must be running before calibration.");

        var options = tuning.Calibration.ToOptions();
        var haasMs = RoutingPlan.HaasMs(preset) * Math.Clamp(surroundIntensityPct, 0, 100) / 100;
        using var microphone = MicrophoneRecorder.OpenLaptopMicrophone();
        var session = new CalibrationSession(engine.SampleRate, options, haasMs);

        return await session.RunAsync(async (laptop, bluetooth, token) =>
        {
            microphone.Start();
            CalibrationCapture? captured = null;
            try
            {
                await Task.Delay(TimeSpan.FromMilliseconds(options.PreRollMs), token).ConfigureAwait(false);
                engine.BeginCalibration(laptop.Samples, bluetooth.Samples);
                var remaining = Math.Max(100, options.RecordMs - options.PreRollMs);
                await Task.Delay(TimeSpan.FromMilliseconds(remaining), token).ConfigureAwait(false);
            }
            finally
            {
                var (samples, startTick) = microphone.Stop();
                engine.EndCalibration();
                var burstStartTick = engine.CalibrationStartedMs;
                var injectionOffset = burstStartTick > 0 && startTick > 0
                    ? Math.Max(0, burstStartTick - startTick)
                    : options.PreRollMs;
                captured = new CalibrationCapture(samples, microphone.SampleRate, injectionOffset);
            }
            return captured ?? throw new InvalidOperationException("The microphone capture returned no samples.");
        }, progress, cancellationToken).ConfigureAwait(false);
    }
}
