using DualWave.Core.Engine;

namespace DualWave.Core.Dsp;

/// <summary>
/// Two-speaker spatial router. Standard with both roles Everything is a bypass so the null test is
/// exact; every other combination runs the v2 signal flow.
/// </summary>
public sealed class SpatialRouter
{
    private readonly int _sampleRate;
    private readonly int _maxFrames;
    private readonly Biquad _dcLeft = new(), _dcRight = new();
    private readonly Compressor _compressor = new();
    private readonly ShortTermLoudnessLeveler _nightLeveler;
    private readonly Biquad _dialogueHighPass = new(), _dialogueLowPass = new();
    private readonly Biquad _sideHighPass = new(), _sideShelf = new();
    private readonly Biquad _ambienceHighPass = new();
    private readonly Biquad _bassLowPass = new();
    private readonly Biquad _laptopPresenceLeft = new(), _laptopPresenceRight = new();
    private readonly Biquad _laptopHighPassLeft = new(), _laptopHighPassRight = new();
    private readonly Biquad _bluetoothHighPass = new();
    private readonly FdnReverb _reverb;
    private readonly BassEnhancer _bassEnhancer = new();
    private DspPreset _preset = PresetLibrary.Standard;
    private double _dialogueGain = 1, _btMidGain = 1, _surroundGain = 1, _wetGain, _ambienceGain = 1, _bassGain = 1;
    private double _correlationLeftPower, _correlationRightPower, _correlationProduct;

    public SpatialRouter(int sampleRate, int maxFrames, int[]? reverbLengths = null)
    {
        _sampleRate = sampleRate; _maxFrames = maxFrames;
        _nightLeveler = new ShortTermLoudnessLeveler(sampleRate);
        _reverb = new FdnReverb(sampleRate, reverbLengths);
        Configure(PresetLibrary.Standard);
    }

    public DspPreset Preset => _preset;
    public int LatencySamples => 0;

    public void Configure(DspPreset preset)
    {
        _preset = preset;
        _dialogueGain = Math.Pow(10, preset.FrontDialogueDb / 20);
        _btMidGain = Math.Pow(10, preset.BtMidGainDb / 20);
        _surroundGain = Math.Pow(10, preset.SurroundGainDb / 20);
        _wetGain = preset.ReverbWetDb <= -120 ? 0 : Math.Pow(10, preset.ReverbWetDb / 20);
        _ambienceGain = Math.Pow(10, preset.AmbienceDb / 20);
        _bassGain = Math.Pow(10, preset.BassGainDb / 20);

        _dcLeft.SetHighPass(_sampleRate, 20); _dcRight.SetHighPass(_sampleRate, 20);
        _compressor.Configure(_sampleRate, preset.CompressorEnabled, preset.CompressorThresholdDb, preset.CompressorRatio,
            preset.CompressorKneeDb, preset.CompressorAttackMs, preset.CompressorReleaseMs);
        _dialogueHighPass.SetHighPass(_sampleRate, 300); _dialogueLowPass.SetLowPass(_sampleRate, 3500);
        _sideHighPass.SetHighPass(_sampleRate, 150); _sideShelf.SetHighShelf(_sampleRate, 5000, preset.SideShelfDb);
        _ambienceHighPass.SetHighPass(_sampleRate, 150);
        _bassLowPass.SetLowPass(_sampleRate, 150);
        _laptopPresenceLeft.SetPeaking(_sampleRate, 2500, 1, preset.PresenceDb);
        _laptopPresenceRight.SetPeaking(_sampleRate, 2500, 1, preset.PresenceDb);
        _laptopHighPassLeft.SetHighPass(_sampleRate, preset.LaptopHighPassHz);
        _laptopHighPassRight.SetHighPass(_sampleRate, preset.LaptopHighPassHz);
        _bluetoothHighPass.SetHighPass(_sampleRate, preset.BluetoothHighPassHz);
        _reverb.Configure(preset.ReverbRt60, preset.ReverbPreDelayMs, preset.ReverbDampHz, _wetGain > 0);
        _bassEnhancer.Configure(_sampleRate, preset.BassEnhancerEnabled, preset.BassDrive, preset.BassHarmonicsDb);
        _everythingLeft.SetHighPass(_sampleRate, 100); _everythingRight.SetHighPass(_sampleRate, 100);
        Reset();
    }

    public void Reset()
    {
        _dcLeft.Reset(); _dcRight.Reset(); _compressor.Reset();
        _nightLeveler.Reset();
        _correlationLeftPower = _correlationRightPower = _correlationProduct = 0;
        _dialogueHighPass.Reset(); _dialogueLowPass.Reset();
        _sideHighPass.Reset(); _sideShelf.Reset(); _ambienceHighPass.Reset(); _bassLowPass.Reset();
        _laptopPresenceLeft.Reset(); _laptopPresenceRight.Reset(); _laptopHighPassLeft.Reset(); _laptopHighPassRight.Reset();
        _bluetoothHighPass.Reset(); _reverb.Reset();
        _everythingLeft.Reset(); _everythingRight.Reset();
    }

    public void Process(Span<float> stereo, int frames, float[] laptop, float[] bluetooth, string laptopRole, string bluetoothRole,
        double surroundIntensityPct, double stereoWidthPct = 0)
    {
        if (frames > _maxFrames) throw new ArgumentOutOfRangeException(nameof(frames));
        if (_preset.Name == "Balanced")
        {
            stereo[..(frames * 2)].CopyTo(laptop);
            stereo[..(frames * 2)].CopyTo(bluetooth);
            return;
        }
        var standard = _preset.Name == "Standard" && laptopRole == OutputRoles.Everything && bluetoothRole == OutputRoles.Everything;
        if (standard)
        {
            for (var frame = 0; frame < frames; frame++)
            {
                var i = frame * 2;
                var left = stereo[i]; var right = stereo[i + 1];
                laptop[i] = left; laptop[i + 1] = right;
                var mono = (left + right) * .5f;
                bluetooth[i] = mono; bluetooth[i + 1] = mono;
            }
            return;
        }

        if (_preset.Name == "NightDialogue") _nightLeveler.Process(stereo, frames);
        _compressor.Process(stereo, frames);
        var intensity = Math.Clamp(surroundIntensityPct, 0, 100) / 100;
        var surround = (float)(_surroundGain * intensity);
        var wetGain = (float)(_wetGain * intensity);
        var laptopFront = laptopRole == OutputRoles.Front;
        var bluetoothSurround = bluetoothRole == OutputRoles.SurroundBass;
        var width = (float)(_preset.FrontWidth * (1 + Math.Clamp(stereoWidthPct, 0, 100) / 100));
        var gd = (float)_dialogueGain;
        var correlationSmoothing = Math.Exp(-1.0 / (.025 * _sampleRate));

        for (var frame = 0; frame < frames; frame++)
        {
            var i = frame * 2;
            var rawLeft = stereo[i];
            var rawRight = stereo[i + 1];
            _correlationLeftPower = correlationSmoothing * _correlationLeftPower + (1 - correlationSmoothing) * rawLeft * rawLeft;
            _correlationRightPower = correlationSmoothing * _correlationRightPower + (1 - correlationSmoothing) * rawRight * rawRight;
            _correlationProduct = correlationSmoothing * _correlationProduct + (1 - correlationSmoothing) * rawLeft * rawRight;
            var correlation = _correlationProduct / Math.Sqrt(Math.Max(1e-12, _correlationLeftPower * _correlationRightPower));
            var speechGate = SmoothStep(.2, .7, correlation);
            var left = _dcLeft.Process(stereo[i]);
            var right = _dcRight.Process(stereo[i + 1]);
            MidSide.Encode(left, right, out var mid, out var side);
            var dialogue = _dialogueLowPass.Process(_dialogueHighPass.Process(mid)) * (float)speechGate;
            var sideFiltered = _sideShelf.Process(_sideHighPass.Process(side));
            var ambience = mid - (float)_preset.Kd * dialogue;
            var reverbInput = .7f * sideFiltered + .3f * ambience;
            _reverb.Process(reverbInput, out var wetLeft, out var wetRight);
            var wet = (wetLeft + wetRight) * .5f * wetGain;
            var bass = _bassLowPass.Process(mid) * (float)_bassGain;
            if (_preset.BassEnhancerEnabled) bass += _bassEnhancer.Process(mid);

            if (laptopFront)
            {
                var frontLeft = mid + width * side + (gd - 1) * dialogue;
                var frontRight = mid - width * side + (gd - 1) * dialogue;
                laptop[i] = _laptopHighPassLeft.Process(_laptopPresenceLeft.Process(frontLeft));
                laptop[i + 1] = _laptopHighPassRight.Process(_laptopPresenceRight.Process(frontRight));
            }
            else
            {
                // Everything uses the full-range stereo input with a 100 Hz device high-pass.
                laptop[i] = _everythingLeft.Process(left);
                laptop[i + 1] = _everythingRight.Process(right);
            }

            if (bluetoothSurround)
            {
                var midFeed = (float)_btMidGain * _ambienceHighPass.Process(ambience) * (float)_ambienceGain
                              + surround * sideFiltered + wet + bass;
                var value = _bluetoothHighPass.Process(midFeed);
                bluetooth[i] = bluetooth[i + 1] = value;
            }
            else
            {
                var value = _bluetoothHighPass.Process(mid);
                bluetooth[i] = bluetooth[i + 1] = value;
            }
        }
    }

    private static double SmoothStep(double low, double high, double value)
    {
        var x = Math.Clamp((value - low) / (high - low), 0, 1);
        return x * x * (3 - 2 * x);
    }

    /// <summary>Digital mono fold-down check for the mid/side width matrix; excludes room acoustics.</summary>
    public static double MonoFoldDownChangeDb(double stereoWidthPct)
    {
        double inputEnergy = 0, foldedEnergy = 0;
        var width = 1 + Math.Clamp(stereoWidthPct, 0, 100) / 100;
        for (var i = 0; i < 256; i++)
        {
            var sample = Math.Sin(2 * Math.PI * i / 32);
            var mid = sample;
            var side = 0.0;
            var left = mid + width * side;
            var right = mid - width * side;
            var folded = (left + right) * .5;
            inputEnergy += sample * sample;
            foldedEnergy += folded * folded;
        }
        return 10 * Math.Log10(foldedEnergy / inputEnergy);
    }

    private readonly Biquad _everythingLeft = new(), _everythingRight = new();
}
