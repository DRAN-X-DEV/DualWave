using System.Buffers.Binary;
using DualWave.Core.Dsp;
using DualWave.Core.Engine;

const int rate = 48_000;
const int seconds = 5;
var outputDirectory = args.FirstOrDefault(x => !x.StartsWith("--", StringComparison.Ordinal))
    ?? Path.Combine(Path.GetTempPath(), "DualWaveToneGen");
Directory.CreateDirectory(outputDirectory);
var clips = new Dictionary<string, float[]>(StringComparer.OrdinalIgnoreCase)
{
    ["speech-like"] = MakeSpeechLike(),
    ["rain"] = MakeRain(),
    ["explosion"] = MakeExplosion(),
    ["music"] = MakeMusic()
};
foreach (var (name, samples) in clips)
{
    var path = Path.Combine(outputDirectory, $"{name}.wav");
    WriteWave(path, samples);
    Console.WriteLine($"Generated {path}");
}

var failed = false;
Console.WriteLine("clip,preset,peak_dbfs,combined_rms_dbfs,result");
foreach (var (clipName, samples) in clips)
    foreach (var presetName in new[] { "Standard", "CinemaSurround", "NightDialogue", "BassTheatre", "VoiceFocus" })
    {
        var roles = presetName == "Standard"
            ? (OutputRoles.Everything, OutputRoles.Everything)
            : (OutputRoles.Front, OutputRoles.SurroundBass);
        var plan = new EngineParams(Preset: presetName,
            Laptop: new OutputParams(DelayMs: 0, Role: roles.Item1),
            Bluetooth: new OutputParams(DelayMs: 0, Role: roles.Item2),
            PresetSettings: PresetLibrary.Get(presetName));
        var engine = new AudioEngine(rate, 4096);
        engine.Publish(plan);
        double energy = 0, peak = 0;
        long count = 0;
        for (var start = 0; start < samples.Length / 2; start += 480)
        {
            var frames = Math.Min(480, samples.Length / 2 - start);
            var block = new float[frames * 2];
            Array.Copy(samples, start * 2, block, 0, block.Length);
            engine.Process(block);
            for (var i = 0; i < frames * 2; i++)
            {
                var laptop = engine.Outputs[0][i];
                var bluetooth = engine.Outputs[1][i];
                var sum = laptop + bluetooth;
                if (!float.IsFinite(laptop) || !float.IsFinite(bluetooth) || !float.IsFinite(sum)) failed = true;
                peak = Math.Max(peak, Math.Max(Math.Abs(laptop), Math.Abs(bluetooth)));
                energy += sum * sum;
                count++;
            }
        }
        var okay = peak <= .95;
        failed |= !okay;
        Console.WriteLine($"{clipName},{presetName},{Db(peak):F2},{Db(Math.Sqrt(energy / count)):F2},{(okay ? "PASS" : "FAIL")}");
    }
return failed ? 1 : 0;

float[] MakeSpeechLike()
{
    var data = new float[rate * seconds * 2];
    for (var i = 0; i < data.Length / 2; i++)
    {
        var t = (double)i / rate;
        var syllable = Math.Pow(Math.Max(0, Math.Sin(2 * Math.PI * 3.2 * t)), 1.5);
        var voiced = Math.Sin(2 * Math.PI * 120 * t) + .55 * Math.Sin(2 * Math.PI * 240 * t) + .25 * Math.Sin(2 * Math.PI * 360 * t);
        var s = (float)(.035 * syllable * voiced);
        data[i * 2] = data[i * 2 + 1] = s;
    }
    return data;
}

float[] MakeRain()
{
    var data = new float[rate * seconds * 2];
    var random = new Random(8102);
    double b0 = 0, b1 = 0, b2 = 0, b3 = 0, b4 = 0, b5 = 0, b6 = 0;
    for (var i = 0; i < data.Length / 2; i++)
    {
        var w = random.NextDouble() * 2 - 1;
        b0 = .99886 * b0 + w * .0555179; b1 = .99332 * b1 + w * .0750759; b2 = .969 * b2 + w * .153852;
        b3 = .8665 * b3 + w * .3104856; b4 = .55 * b4 + w * .5329522; b5 = -.7616 * b5 - w * .016898;
        var s = (float)((b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * .5362) * .035);
        b6 = w * .115926;
        data[i * 2] = s; data[i * 2 + 1] = s * .97f;
    }
    return data;
}

float[] MakeExplosion()
{
    var data = new float[rate * seconds * 2];
    var random = new Random(117);
    double low = 0;
    for (var i = 0; i < data.Length / 2; i++)
    {
        var t = (double)i / rate;
        var envelope = Math.Exp(-Math.Max(0, t - .25) * 4) * (t < .25 ? t / .25 : 1);
        var white = random.NextDouble() * 2 - 1;
        low = .992 * low + .008 * white;
        var s = (float)(.6 * envelope * (low + .25 * white));
        data[i * 2] = data[i * 2 + 1] = s;
    }
    return data;
}

float[] MakeMusic()
{
    var data = new float[rate * seconds * 2];
    var notes = new[] { 220.0, 261.63, 329.63, 392.0 };
    for (var i = 0; i < data.Length / 2; i++)
    {
        var t = (double)i / rate;
        var chord = notes.Sum(f => Math.Sin(2 * Math.PI * f * t)) / notes.Length;
        var bass = Math.Sin(2 * Math.PI * 55 * t) * (.5 + .5 * Math.Sin(2 * Math.PI * 1.5 * t));
        var s = (float)(.07 * chord + .05 * bass);
        data[i * 2] = s;
        data[i * 2 + 1] = (float)(.07 * chord + .05 * bass);
    }
    return data;
}

static void WriteWave(string path, float[] samples)
{
    using var stream = File.Create(path);
    using var writer = new BinaryWriter(stream);
    var dataBytes = samples.Length * 2;
    writer.Write("RIFF"u8); writer.Write(36 + dataBytes); writer.Write("WAVE"u8);
    writer.Write("fmt "u8); writer.Write(16); writer.Write((short)1); writer.Write((short)2);
    writer.Write(rate); writer.Write(rate * 4); writer.Write((short)4); writer.Write((short)16);
    writer.Write("data"u8); writer.Write(dataBytes);
    foreach (var sample in samples)
    {
        var pcm = (short)Math.Clamp((int)Math.Round(Math.Clamp(sample, -1, 1) * 32767), short.MinValue, short.MaxValue);
        writer.Write(pcm);
    }
}

static double Db(double value) => value <= 1e-12 ? -120 : 20 * Math.Log10(value);
