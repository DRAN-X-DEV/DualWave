using System.Text.Json;
using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using DualWave.Windows;
using DualWave.Windows.Wasapi;

if (!OperatingSystem.IsWindows()) { Console.Error.WriteLine("DualWave.Probe requires Windows 10 19041 or newer."); return 2; }
var command = args.FirstOrDefault()?.ToLowerInvariant() ?? "all";
var catalog = new EndpointCatalog(); var defaults = new DefaultDeviceService();
var report = new ProbeReport { WindowsBuild = Environment.OSVersion.Version.Build };
var tuning = LoadTuning();
var latencyMs = tuning.LatencyProfiles.TryGetValue("Balanced", out var balanced) ? balanced.BufferMs : 50;
var smokeSeconds = Math.Max(0, tuning.SmokeTestSeconds);
var attempts = new List<RenderAttempt>();
var smokePassed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
Action<RenderAttempt> onAttempt = attempt => { attempts.Add(attempt); PrintAttempt(attempt); };
var chain = new RenderStrategyChain(RendererFactory.Create(tuning), tuning.OpenRetries, tuning.RetryWaitMs, onAttempt);

try
{
    var renderEndpoints = catalog.GetRenderEndpoints().ToArray();
    var captureEndpoints = catalog.GetCaptureEndpoints().ToArray();
    report.Endpoints = renderEndpoints.Concat(captureEndpoints).ToArray();
    if (command != "baseline")
        foreach (var endpoint in report.Endpoints) Console.WriteLine($"{(endpoint.IsActive ? "PASS" : "WARN")} {endpoint.Kind}: {endpoint.Name} [{endpoint.Format.SampleRate} Hz, {endpoint.Format.Channels} ch]");
    if (command == "devices" && args.Contains("--verbose", StringComparer.OrdinalIgnoreCase))
    {
        foreach (var endpoint in catalog.GetRenderEndpointDiagnostics())
        {
            var defaultPeriod = endpoint.DefaultPeriodMs?.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) ?? "n/a";
            var minimumPeriod = endpoint.MinimumPeriodMs?.ToString("F3", System.Globalization.CultureInfo.InvariantCulture) ?? "n/a";
            Console.WriteLine($"RENDER ID={endpoint.Id}");
            Console.WriteLine($"  Name={endpoint.FriendlyName}");
            Console.WriteLine($"  DeviceInstanceId={endpoint.DeviceInstanceId}");
            Console.WriteLine($"  EnumeratorName={endpoint.EnumeratorName}");
            Console.WriteLine($"  State={endpoint.State}");
            Console.WriteLine($"  MixFormat={endpoint.MixFormat}");
            Console.WriteLine($"  DevicePeriodDefaultMs={defaultPeriod} MinimumMs={minimumPeriod}");
            Console.WriteLine($"  Classification={endpoint.Classification} Offered={endpoint.Offered} ({endpoint.ClassificationReason})");
            if (!string.IsNullOrEmpty(endpoint.AudioClientError)) Console.WriteLine($"  AudioClientError={endpoint.AudioClientError}");
        }
    }
    var cable = report.Endpoints.FirstOrDefault(x => x.Kind == EndpointKind.VirtualCable);
    var outputs = renderEndpoints.Where(x => x.Kind != EndpointKind.VirtualCable && x.IsActive && x.Id.Length > 0).ToArray();

    if (command == "baseline")
    {
        var requestedName = ReadStringOption(args, "--device", "");
        var candidates = catalog.GetRenderEndpointDiagnostics()
            .Where(x => x.FriendlyName.Contains(requestedName, StringComparison.OrdinalIgnoreCase))
            .Where(x => !x.ClassificationReason.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.State.Equals("Active", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (string.IsNullOrWhiteSpace(requestedName) || candidates.Length == 0)
        {
            report.Verdicts["baseline"] = $"FAIL: no render endpoint matched '{requestedName}'";
        }
        else
        {
            var endpoint = candidates[0];
            var seconds = ReadIntOption(args, "--seconds", 5);
            Console.WriteLine($"Baseline device={requestedName}");
            Console.WriteLine($"DeviceId={endpoint.Id}");
            Console.WriteLine($"FriendlyName={endpoint.FriendlyName}");
            Console.WriteLine($"State={endpoint.State}");
            Console.WriteLine($"MixFormat={endpoint.MixFormat}");
            Console.WriteLine($"Strategy=plain NAudio WasapiOut; Shared; EventSync; 200 ms; 440 Hz at -20 dBFS for {seconds} s");
            try
            {
                ProbeAudio.WasapiOutBaseline(endpoint.Id, TimeSpan.FromSeconds(seconds));
                report.Verdicts["baseline"] = $"PASS: {seconds} s 440 Hz at -20 dBFS through plain WasapiOut";
            }
            catch (Exception ex)
            {
                report.Verdicts["baseline"] = $"FAIL: plain WasapiOut baseline threw 0x{ex.HResult:X8}";
                Console.WriteLine("FullException:");
                Console.WriteLine(ex.ToString());
            }
        }
    }

    if (command is "default-switch" or "all")
    {
        if (string.IsNullOrEmpty(cable.Id)) report.Verdicts["default-switch"] = "WARN: no virtual cable found";
        else
        {
            var original = defaults.GetDefaults(); var changed = false; string? error = null; var restored = false;
            try { changed = defaults.SetDefault(cable.Id, out error); }
            finally { restored = defaults.Restore(original, out var restoreError); error ??= restoreError; }
            report.Verdicts["default-switch"] = changed && restored ? "PASS" : $"WARN: {error ?? "IPolicyConfig did not set the cable as default"}";
        }
    }

    if (command is "loopback" or "all")
    {
        if (string.IsNullOrEmpty(cable.Id)) report.Verdicts["loopback"] = "WARN: no virtual cable found";
        else
        {
            var seconds = ReadIntOption(args, "--seconds", 10);
            var result = ProbeAudio.Loopback(cable, seconds); report.Metrics["loopbackRms"] = result.Rms; report.Metrics["loopbackMaxGapMs"] = result.MaxGapMs; report.Metrics["loopbackPackets"] = result.Packets;
            report.Verdicts["loopback"] = result.Packets > 0 && result.MaxGapMs <= 50 && result.Rms > 0.0001 ? "PASS" : "WARN: no audible signal or packet gaps exceeded 50 ms";
        }
    }

    if (command is "smoke" or "all")
    {
        var candidates = renderEndpoints.Where(x => x.Kind == EndpointKind.Bluetooth && x.IsActive).ToArray();
        if (candidates.Length == 0) report.Verdicts["smoke"] = "WARN: no active Bluetooth render endpoints";
        else
        {
            var results = new List<string>();
            foreach (var endpoint in candidates)
            {
                Console.WriteLine($"Smoke candidate: {endpoint.Name} ({endpoint.Format.SampleRate} Hz, {endpoint.Format.Channels} ch)");
                try
                {
                    var result = chain.Open(endpoint, CachedStrategy(endpoint), latencyMs, smokeSeconds);
                    Console.WriteLine($"✔ {endpoint.Name}: strategy=S{(int)result.Strategy}");
                    results.Add($"✔ {endpoint.Name} S{(int)result.Strategy}");
                    smokePassed.Add(endpoint.Id);
                    CacheStrategy(endpoint, result.Strategy, onlyIfUnset: true);
                    result.Renderer.Dispose();
                }
                catch (RenderOpenException ex)
                {
                    Console.WriteLine($"✖ {endpoint.Name}: {ex.Message}");
                    results.Add($"✖ {endpoint.Name}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"✖ {endpoint.Name}: 0x{ex.HResult:X8} {ex.Message}");
                    results.Add($"✖ {endpoint.Name}");
                }
            }
            report.Verdicts["smoke"] = results.All(x => x.StartsWith("✔", StringComparison.Ordinal)) ? "PASS: " + string.Join("; ", results) : "WARN: " + string.Join("; ", results);
        }
    }

    if (command == "tone" || command == "all")
    {
        var targetName = ReadStringOption(args, "--device", ReadStringOption(args, "--endpoint", ""));
        var strategyText = ReadStringOption(args, "--strategy", "");
        RenderStrategy? only = int.TryParse(strategyText, out var strategyNumber) && Enum.IsDefined((RenderStrategy)strategyNumber)
            ? (RenderStrategy)strategyNumber
            : null;
        var selected = string.IsNullOrWhiteSpace(targetName)
            ? SelectToneOutputs(outputs, smokePassed)
            : FindToneTarget(targetName, outputs, catalog.GetRenderEndpointDiagnostics()).ToArray();
        if (selected.Length == 0)
        {
            report.Verdicts["tone"] = $"WARN: no active render endpoint matched '{targetName}'";
        }
        else
        {
            var seconds = command == "all" ? 2 : ReadIntOption(args, "--seconds", 5);
            var opened = new List<(AudioEndpoint Endpoint, RenderOpenResult Result)>();
            try
            {
                foreach (var endpoint in selected) opened.Add((endpoint, chain.Open(endpoint, CachedStrategy(endpoint), latencyMs, smokeSeconds, only)));
                var toneTasks = opened.Select(item => Task.Run(() => ProbeAudio.ToneThrough(item.Result.Renderer, seconds))).ToArray();
                await Task.WhenAll(toneTasks);
                if (only is null)
                    foreach (var item in opened) CacheStrategy(item.Endpoint, item.Result.Strategy, onlyIfUnset: false);
                report.Verdicts["tone"] = $"PASS: 1 kHz tone written to {string.Join(", ", opened.Select(x => x.Endpoint.Name))}";
            }
            catch (Exception ex)
            {
                report.Verdicts["tone"] = $"FAIL: {ex.Message}";
            }
            finally
            {
                foreach (var item in opened) item.Result.Renderer.Dispose();
            }
        }
    }

    if (command is "volume-selftest" or "all")
    {
        if (string.IsNullOrEmpty(cable.Id)) report.Verdicts["volume-selftest"] = "WARN: no virtual cable found";
        else
        {
            var result = ProbeAudio.VolumeSelfTest(cable); report.Metrics["volumeSelfTestRmsRatio50To100"] = result.Ratio;
            report.Metrics["volumeSelfTestRmsAt100"] = result.RmsAt100; report.Metrics["volumeSelfTestRmsAt50"] = result.RmsAt50;
            report.Verdicts["volume-selftest"] = result.RmsAt100 > 1e-6 ? (result.Follows ? "PASS: loopback follows endpoint volume" : "PASS: engine must apply endpoint volume as gain") : "WARN: loopback tone was not detected";
        }
    }

    if (command is "calibrate" or "avlag")
    {
        var selected = SelectTwoOutputs(outputs, smokePassed);
        if (string.IsNullOrEmpty(cable.Id)) report.Verdicts[command] = "WARN: no virtual cable found";
        else if (selected.Length != 2) report.Verdicts[command] = "WARN: two active playback outputs are required";
        else
        {
            var preset = ReadStringOption(args, "--preset", "Standard");
            report.Verdicts[command] = command == "calibrate"
                ? ProbeCalibration.Run(cable, selected, defaults, tuning, preset, report, onAttempt)
                : ProbeCalibration.RunAvLag(cable, selected, defaults, tuning, preset, report, onAttempt);
        }
    }

    if (command is "route" or "bt-stress" or "engine" or "all")
    {
        var key = command == "all" ? "route" : command;
        var selected = SelectTwoOutputs(outputs, smokePassed);
        if (string.IsNullOrEmpty(cable.Id)) report.Verdicts[key] = "WARN: no virtual cable found";
        else if (selected.Length != 2) report.Verdicts[key] = "WARN: two active playback outputs are required";
        else
        {
            var minutes = command switch { "all" => 2, "bt-stress" => 10, "engine" => ReadIntOption(args, "--minutes", 60), _ => ReadIntOption(args, "--minutes", 2) };
            var preset = ReadStringOption(args, "--preset", "Standard");
            report.Verdicts[key] = ProbeRoute.Run(cable, selected, defaults, minutes, preset, report, command == "bt-stress", tuning, onAttempt);
        }
    }

    if (command == "devices") report.Verdicts["devices"] = "PASS";
    report.RenderAttempts = attempts;
    var path = Path.Combine(AppContext.BaseDirectory, "probe-report.json");
    await File.WriteAllTextAsync(path, JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    foreach (var verdict in report.Verdicts) Console.WriteLine(verdict.Value);
    Console.WriteLine($"Report: {path}");
    return report.Verdicts.Values.Any(x => x.StartsWith("FAIL", StringComparison.Ordinal)) ? 1 : 0;
}
catch (Exception ex)
{
    report.Verdicts[command] = "FAIL: " + ex.Message;
    report.RenderAttempts = attempts;
    await File.WriteAllTextAsync(Path.Combine(AppContext.BaseDirectory, "probe-report.json"), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
    Console.Error.WriteLine(report.Verdicts[command]); return 1;
}

static TuningConfig LoadTuning()
{
    var path = Path.Combine(AppContext.BaseDirectory, "tuning.default.json");
    return File.Exists(path) ? TuningConfig.Load(path) : new TuningConfig();
}
static string ProbeSettingsPath() => Path.Combine(DualWave.Core.Settings.ProductPaths.DataDirectory, "settings.json");
static int? CachedStrategy(AudioEndpoint endpoint)
{
    try
    {
        var settings = new SettingsStore(ProbeSettingsPath()).Load();
        return settings.Outputs.FirstOrDefault(x => x.EndpointId == endpoint.Id)?.Strategy;
    }
    catch (Exception) { return null; }
}
static void CacheStrategy(AudioEndpoint endpoint, RenderStrategy strategy, bool onlyIfUnset)
{
    try
    {
        var path = ProbeSettingsPath();
        var store = new SettingsStore(path);
        var settings = store.Load();
        var index = settings.Outputs.FindIndex(x => x.EndpointId == endpoint.Id);
        if (index < 0) return;
        if (onlyIfUnset && settings.Outputs[index].Strategy is not null && !string.IsNullOrEmpty(settings.Outputs[index].EndpointId)) return;
        settings.Outputs[index] = settings.Outputs[index] with { EndpointId = endpoint.Id, Strategy = (int)strategy };
        store.Save(settings);
        Console.WriteLine($"Cached strategy S{(int)strategy} for {endpoint.Name} in {path}");
    }
    catch (Exception ex) { Console.WriteLine($"WARN: could not cache strategy: {ex.Message}"); }
}
static void PrintAttempt(RenderAttempt attempt) =>
    Console.WriteLine($"  Strategy=S{(int)attempt.Strategy} attempt={attempt.Attempt} {(attempt.Success ? "PASS" : "FAIL")} hresult={(attempt.HResult is uint hresult ? $"0x{hresult:X8}" : "n/a")} step={attempt.Step} {attempt.Message}");
static int ReadIntOption(string[] arguments, string option, int fallback)
{
    var index = Array.IndexOf(arguments, option); return index >= 0 && index + 1 < arguments.Length && int.TryParse(arguments[index + 1], out var parsed) ? Math.Clamp(parsed, 1, 3600) : fallback;
}
static string ReadStringOption(string[] arguments, string option, string fallback)
{
    var index = Array.IndexOf(arguments, option); return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : fallback;
}
static AudioEndpoint[] SelectTwoOutputs(AudioEndpoint[] endpoints, HashSet<string> smokePassed)
{
    var pair = DeviceSelection.ChooseTwoOutputs(endpoints.OrderByDescending(x => smokePassed.Contains(x.Id)).ToArray(), null, null);
    return pair.First is { } first && pair.Second is { } second ? [first, second] : [];
}
static AudioEndpoint[] SelectToneOutputs(AudioEndpoint[] endpoints, HashSet<string> smokePassed) =>
    SelectTwoOutputs(endpoints, smokePassed);
static IEnumerable<AudioEndpoint> FindToneTarget(string name, AudioEndpoint[] active, IReadOnlyList<RenderEndpointDiagnostic> diagnostics)
{
    var match = active.FirstOrDefault(x => x.Name.Contains(name, StringComparison.OrdinalIgnoreCase));
    if (!string.IsNullOrEmpty(match.Id)) return [match];
    var diagnostic = diagnostics.FirstOrDefault(x => x.FriendlyName.Contains(name, StringComparison.OrdinalIgnoreCase) &&
                                                     !x.ClassificationReason.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase));
    if (diagnostic is null) return [];
    var kind = Enum.TryParse<EndpointKind>(diagnostic.Classification, out var parsed) ? parsed : EndpointKind.Other;
    return [new AudioEndpoint(diagnostic.Id, diagnostic.FriendlyName, kind, new AudioFormat(48_000, 2), diagnostic.State.Equals("Active", StringComparison.OrdinalIgnoreCase))];
}
internal sealed class ProbeReport
{
    public int WindowsBuild { get; set; }
    public AudioEndpoint[] Endpoints { get; set; } = [];
    public List<RenderAttempt> RenderAttempts { get; set; } = [];
    public Dictionary<string, string> Verdicts { get; set; } = new();
    public Dictionary<string, double> Metrics { get; set; } = new();
}
