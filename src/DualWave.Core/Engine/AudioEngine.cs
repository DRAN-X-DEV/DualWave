using DualWave.Core.Buffers;
using DualWave.Core.Dsp;

namespace DualWave.Core.Engine;

/// <summary>Allocation-free two-output router with the v2 DSP, limiters, delays, and meters.</summary>
public sealed class AudioEngine
{
    private readonly DelayLine[] _delays;
    private readonly Limiter[] _limiters;
    private readonly GainRamp[] _gains;
    private readonly SpatialRouter _router;
    private readonly MeterBank _meters;
    private readonly int _sampleRate;
    private readonly float[] _work;
    private readonly float[] _laptopFeed;
    private readonly float[] _bluetoothFeed;
    private readonly float[][] _pathScratch;
    private readonly Biquad[] _laptopHighPass = [new(), new(), new(), new(), new(), new(), new(), new()];
    private readonly Biquad[][] _outputEq = [[new(), new(), new(), new(), new(), new(), new(), new(), new(), new()], [new(), new(), new(), new(), new(), new(), new(), new(), new(), new()]];
    private readonly double[][] _configuredEq = [Enumerable.Repeat(double.NaN, 5).ToArray(), Enumerable.Repeat(double.NaN, 5).ToArray()];
    private readonly bool[] _configuredEqEnabled = new bool[2];
    private static readonly double[] EqFrequencies = [80, 250, 800, 2500, 8000];
    private EngineParams _parameters = new();
    private string _configuredPreset = "Standard";
    private string _lastLaptopRole = OutputRoles.Everything;
    private string _lastBluetoothRole = OutputRoles.Everything;
    private int _fadeIn;
    private readonly int _fadeSamples;
    private readonly float[] _fadeFactors;
    private float[]? _calibrationLaptop;
    private float[]? _calibrationBluetooth;
    private int _calibrationPosition;
    private int _calibrationLength;
    private int _calibrationActive;
    private long _calibrationStartedMs;

    public AudioEngine(int sampleRate, int maximumBlockFrames = 4096)
    {
        if (sampleRate <= 0 || maximumBlockFrames <= 0) throw new ArgumentOutOfRangeException();
        _sampleRate = sampleRate; MaximumBlockFrames = maximumBlockFrames;
        _delays = [new(sampleRate), new(sampleRate)];
        _limiters = [new(sampleRate), new(sampleRate)];
        _gains = [new(sampleRate), new(sampleRate)];
        _router = new SpatialRouter(sampleRate, maximumBlockFrames);
        _meters = new MeterBank(sampleRate);
        _work = new float[maximumBlockFrames * 2];
        _laptopFeed = new float[maximumBlockFrames * 2];
        _bluetoothFeed = new float[maximumBlockFrames * 2];
        _pathScratch = [new float[maximumBlockFrames * 2], new float[maximumBlockFrames * 2]];
        var hpfQs = new[] { .5097956, .6013449, .8999762, 2.5629154 };
        for (var stage = 0; stage < hpfQs.Length; stage++)
        {
            _laptopHighPass[stage].SetHighPass(sampleRate, 180, hpfQs[stage]);
            _laptopHighPass[stage + 4].SetHighPass(sampleRate, 180, hpfQs[stage]);
        }
        _fadeSamples = Math.Max(1, sampleRate / 10);
        _fadeFactors = new float[maximumBlockFrames];
        Outputs = [new float[maximumBlockFrames * 2], new float[maximumBlockFrames * 2]];
    }

    public int MaximumBlockFrames { get; }
    public int LatencySamples => _limiters[0].LatencySamples;
    public float[][] Outputs { get; }
    public MeterBank Meters => _meters;
    public void Publish(EngineParams parameters) => Volatile.Write(ref _parameters, parameters);
    public EngineParams Parameters => Volatile.Read(ref _parameters);
    public bool IsCalibrating => Volatile.Read(ref _calibrationActive) != 0;
    public long CalibrationStartedMs => Interlocked.Read(ref _calibrationStartedMs);

    /// <summary>
    /// Replaces the normal output with the two calibration bursts. Both bursts start at the same
    /// internal sample index; the paths' renderers and radios add their own latency after this point.
    /// </summary>
    public void BeginCalibration(float[] laptopBurst, float[] bluetoothBurst)
    {
        ArgumentNullException.ThrowIfNull(laptopBurst);
        ArgumentNullException.ThrowIfNull(bluetoothBurst);
        if (laptopBurst.Length == 0 || laptopBurst.Length != bluetoothBurst.Length)
            throw new ArgumentException("Calibration bursts must be non-empty and the same length.");
        _calibrationLaptop = laptopBurst;
        _calibrationBluetooth = bluetoothBurst;
        _calibrationLength = laptopBurst.Length;
        Volatile.Write(ref _calibrationPosition, 0);
        Interlocked.Exchange(ref _calibrationStartedMs, 0);
        _fadeIn = 0;
        Volatile.Write(ref _calibrationActive, 1);
    }

    public void EndCalibration()
    {
        Volatile.Write(ref _calibrationActive, 0);
        _calibrationLaptop = null;
        _calibrationBluetooth = null;
        _calibrationLength = 0;
        Volatile.Write(ref _calibrationPosition, 0);
        _fadeIn = _fadeSamples;
    }

    public void Process(ReadOnlySpan<float> stereoInput)
    {
        if ((stereoInput.Length & 1) != 0 || stereoInput.Length > _work.Length)
            throw new ArgumentException("Block must fit the preallocated stereo buffer.");
        var frames = stereoInput.Length / 2;
        if (Volatile.Read(ref _calibrationActive) != 0)
        {
            ProcessCalibration(frames);
            return;
        }
        var p = Volatile.Read(ref _parameters);
        var preset = p.EffectivePreset;
        var laptopParams = p.GetOutput(0);
        var bluetoothParams = p.GetOutput(1);
        ConfigureOutputEq(0, laptopParams);
        ConfigureOutputEq(1, bluetoothParams);

        var presetChanged = !string.Equals(preset.Name, _configuredPreset, StringComparison.Ordinal);
        var roleChanged = !string.Equals(laptopParams.Role, _lastLaptopRole, StringComparison.Ordinal) ||
                          !string.Equals(bluetoothParams.Role, _lastBluetoothRole, StringComparison.Ordinal);
        if (presetChanged)
        {
            _router.Configure(preset);
            for (var path = 0; path < _limiters.Length; path++)
                _limiters[path].Configure(-0.5, _sampleRate, 80);
            _configuredPreset = preset.Name;
        }
        if (presetChanged || roleChanged) _fadeIn = _fadeSamples;
        _lastLaptopRole = laptopParams.Role;
        _lastBluetoothRole = bluetoothParams.Role;
        for (var frame = 0; frame < frames; frame++)
        {
            if (_fadeIn > 0)
            {
                _fadeFactors[frame] = 1f - (float)_fadeIn / _fadeSamples;
                _fadeIn--;
            }
            else _fadeFactors[frame] = 1f;
        }

        var inputGain = Math.Clamp(p.InputGain, 0, 4);
        var master = p.MasterMute ? 0 : VolumeCurve(p.MasterVolumePct) * Math.Pow(10, Math.Clamp(p.LoudnessDb, 0, 9) / 20);
        for (var i = 0; i < stereoInput.Length; i++) _work[i] = stereoInput[i] * (float)inputGain;
        _meters.Update(2, _work.AsSpan(0, stereoInput.Length), frames, Environment.TickCount64);

        _router.Process(_work.AsSpan(0, stereoInput.Length), frames, _laptopFeed, _bluetoothFeed,
            laptopParams.Role, bluetoothParams.Role, p.SurroundIntensityPct, p.StereoWidthPct);

        var presetTrim = Math.Pow(10, Math.Clamp(preset.OutputLevelTrimDb, -12, 12) / 20);
        var sharedOutputGain = master * presetTrim;
        ProcessPath(0, _laptopFeed, laptopParams, stereoInput.Length, frames, sharedOutputGain);
        ProcessPath(1, _bluetoothFeed, bluetoothParams, stereoInput.Length, frames, sharedOutputGain);
    }

    private void ProcessCalibration(int frames)
    {
        var laptop = _calibrationLaptop;
        var bluetooth = _calibrationBluetooth;
        if (laptop is null || bluetooth is null) return;
        var position = Volatile.Read(ref _calibrationPosition);
        if (position == 0 && Interlocked.Read(ref _calibrationStartedMs) == 0)
            Interlocked.Exchange(ref _calibrationStartedMs, Environment.TickCount64);
        for (var frame = 0; frame < frames; frame++)
        {
            var sample = position < _calibrationLength ? laptop[position] : 0f;
            var bluetoothSample = position < _calibrationLength ? bluetooth[position] : 0f;
            var i = frame * 2;
            Outputs[0][i] = sample; Outputs[0][i + 1] = sample;
            Outputs[1][i] = bluetoothSample; Outputs[1][i + 1] = bluetoothSample;
            position++;
        }
        _meters.Update(0, Outputs[0].AsSpan(0, frames * 2), frames, Environment.TickCount64);
        _meters.Update(1, Outputs[1].AsSpan(0, frames * 2), frames, Environment.TickCount64);
        Volatile.Write(ref _calibrationPosition, position);
    }

    private void ProcessPath(int path, float[] feed, OutputParams settings, int samples, int frames, double sharedGain)
    {
        var target = settings.Enabled && !settings.Mute ? VolumeCurve(settings.VolumePct) : 0;
        _gains[path].SetTarget(target);
        var scratch = _pathScratch[path];
        var balance = (float)Math.Clamp(settings.Balance, -1, 1);
        var leftLevel = 1 - Math.Max(0, balance);
        var rightLevel = 1 + Math.Min(0, balance);
        for (var frame = 0; frame < frames; frame++)
        {
            var gain = _gains[path].Next() * _fadeFactors[frame] * (float)sharedGain;
            var i = frame * 2;
            var left = feed[i];
            var right = feed[i + 1];
            if (settings.EqEnabled)
            {
                for (var band = 0; band < 5; band++)
                {
                    left = _outputEq[path][band].Process(left);
                    right = _outputEq[path][band + 5].Process(right);
                }
            }
            if (path == 0 && _configuredPreset != "Balanced")
            {
                for (var stage = 0; stage < 4; stage++)
                {
                    left = _laptopHighPass[stage].Process(left);
                    right = _laptopHighPass[stage + 4].Process(right);
                }
            }
            scratch[i] = left * gain * leftLevel;
            scratch[i + 1] = right * gain * rightLevel;
        }
        _limiters[path].Process(scratch.AsSpan(0, samples), frames);
        _meters.Update(path, scratch.AsSpan(0, samples), frames, Environment.TickCount64);
        _delays[path].SetDelay(settings.DelayMs, _sampleRate, Math.Max(1, _sampleRate / 50));
        _delays[path].Process(scratch.AsSpan(0, samples), Outputs[path].AsSpan(0, samples));
    }

    private void ConfigureOutputEq(int path, OutputParams settings)
    {
        if (_configuredEqEnabled[path] != settings.EqEnabled)
        {
            _configuredEqEnabled[path] = settings.EqEnabled;
            foreach (var filter in _outputEq[path]) filter.Reset();
        }
        for (var band = 0; band < 5; band++)
        {
            var gain = settings.EqBandsDb is { Length: > 0 } values && band < values.Length
                ? Math.Clamp(values[band], -6, 6)
                : 0;
            if (Math.Abs(_configuredEq[path][band] - gain) < 1e-9) continue;
            _configuredEq[path][band] = gain;
            _outputEq[path][band].SetPeaking(_sampleRate, EqFrequencies[band], 1, gain);
            _outputEq[path][band + 5].SetPeaking(_sampleRate, EqFrequencies[band], 1, gain);
            _outputEq[path][band].Reset();
            _outputEq[path][band + 5].Reset();
        }
    }

    public static double VolumeCurve(double percent)
    {
        var v = Math.Clamp(percent, 0, 150);
        return v <= 100 ? Math.Pow(v / 100, 2) : Math.Pow(10, ((v - 100) / 50 * 6) / 20);
    }
}
