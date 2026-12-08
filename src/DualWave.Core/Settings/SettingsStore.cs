using System.Text.Json;

namespace DualWave.Core.Settings;

public sealed class SettingsStore(string path)
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };

    public AppSettings Load()
    {
        if (!File.Exists(path)) return new AppSettings();
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            var version = root.TryGetProperty("version", out var versionElement) && versionElement.TryGetInt32(out var parsedVersion)
                ? parsedVersion
                : 2;
            return version switch
            {
                0 => MigrateVersionZero(root),
                1 => MigrateVersionOne(root),
                _ => JsonSerializer.Deserialize<AppSettings>(root.GetRawText(), Options) ?? new AppSettings()
            };
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            var backup = path + ".bad"; if (File.Exists(backup)) backup += "." + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff");
            File.Move(path, backup); return new AppSettings();
        }
    }

    /// <summary>Legacy flat settings (no versioned output list). Speaker3/bt2 is intentionally dropped in v2.</summary>
    private static AppSettings MigrateVersionZero(JsonElement root)
    {
        var settings = new AppSettings();
        if (root.TryGetProperty("preset", out var preset) && preset.ValueKind == JsonValueKind.String) settings.Preset = preset.GetString() ?? settings.Preset;
        if (root.TryGetProperty("volume", out var volume) && volume.TryGetDouble(out var v)) settings.MasterVolumePct = Math.Clamp(v, 0, 100);
        if (root.TryGetProperty("frontDelayMs", out var delay) && delay.TryGetDouble(out var d)) settings.Outputs[0] = settings.Outputs[0] with { DelayMs = Math.Clamp(d, 0, 500) };
        if (root.TryGetProperty("bt1EndpointId", out var bt1) && bt1.ValueKind == JsonValueKind.String) settings.Outputs[1] = settings.Outputs[1] with { EndpointId = bt1.GetString() ?? "" };
        return settings;
    }

    /// <summary>Version 1 had Front + Speaker2 + Speaker3. Keep Front as Laptop, map Speaker2 to Bluetooth, drop Speaker3.</summary>
    private static AppSettings MigrateVersionOne(JsonElement root)
    {
        var settings = new AppSettings();
        CopyScalars(root, settings);

        if (root.TryGetProperty("outputs", out var outputs) && outputs.ValueKind == JsonValueKind.Array)
        {
            var entries = outputs.EnumerateArray().ToArray();
            if (entries.Length > 0) settings.Outputs[0] = MapLaptop(entries[0], settings.Outputs[0]);
            if (entries.Length > 1) settings.Outputs[1] = MapBluetooth(entries[1], settings.Outputs[1]);
        }

        settings.Version = 2;
        return settings;
    }

    private static void CopyScalars(JsonElement root, AppSettings settings)
    {
        settings.CaptureEndpointId = ReadString(root, "captureEndpointId", settings.CaptureEndpointId);
        settings.KeepCableAsDefault = ReadBool(root, "keepCableAsDefault", settings.KeepCableAsDefault);
        settings.MasterVolumePct = ReadDouble(root, "masterVolumePct", settings.MasterVolumePct);
        settings.LoudnessDb = Math.Clamp(ReadDouble(root, "loudnessDb", settings.LoudnessDb), 0, 9);
        settings.MasterMute = ReadBool(root, "masterMute", settings.MasterMute);
        settings.Preset = ReadString(root, "preset", settings.Preset);
        settings.SurroundIntensityPct = ReadDouble(root, "surroundIntensityPct", settings.SurroundIntensityPct);
        settings.StereoWidthPct = ReadDouble(root, "stereoWidthPct", settings.StereoWidthPct);
        settings.LatencyProfile = ReadString(root, "latencyProfile", settings.LatencyProfile);
        settings.StartWithWindows = ReadBool(root, "startWithWindows", settings.StartWithWindows);
        settings.StartMinimized = ReadBool(root, "startMinimized", settings.StartMinimized);
        settings.CloseToTray = ReadBool(root, "closeToTray", settings.CloseToTray);
        settings.WizardCompleted = ReadBool(root, "wizardCompleted", settings.WizardCompleted);
        settings.LoopbackFollowsEndpointVolume = ReadBool(root, "loopbackFollowsEndpointVolume", settings.LoopbackFollowsEndpointVolume);
        settings.Appearance = ReadString(root, "appearance", settings.Appearance);
        settings.MeasuredAvLagMs = ReadNullableDouble(root, "measuredAvLagMs");

        if (root.TryGetProperty("window", out var window) && window.ValueKind == JsonValueKind.Object)
        {
            settings.Window = new WindowSettings
            {
                X = ReadNullableInt(window, "x"),
                Y = ReadNullableInt(window, "y"),
                W = (int)ReadDouble(window, "w", settings.Window.W),
                H = (int)ReadDouble(window, "h", settings.Window.H)
            };
        }
    }

    private static OutputSettings MapLaptop(JsonElement source, OutputSettings fallback) => fallback with
    {
        EndpointId = ReadString(source, "endpointId", fallback.EndpointId),
        Role = ReadString(source, "role", "Front").Equals("Everything", StringComparison.OrdinalIgnoreCase) ? "Everything" : "Front",
        VolumePct = ReadDouble(source, "volumePct", fallback.VolumePct),
        Mute = ReadBool(source, "mute", fallback.Mute),
        AutoAlign = ReadBool(source, "autoAlign", fallback.AutoAlign),
        DelayMs = ReadDouble(source, "delayMs", fallback.DelayMs),
        TrimMs = ReadDouble(source, "trimMs", fallback.TrimMs),
        MeasuredLatencyMs = ReadNullableDouble(source, "measuredLatencyMs"),
        Enabled = ReadBool(source, "enabled", fallback.Enabled),
        Strategy = ReadNullableInt(source, "strategy")
    };

    private static OutputSettings MapBluetooth(JsonElement source, OutputSettings fallback) => fallback with
    {
        EndpointId = ReadString(source, "endpointId", fallback.EndpointId),
        Role = ReadString(source, "role", "SurroundBass").Equals("Everything", StringComparison.OrdinalIgnoreCase) ? "Everything" : "SurroundBass",
        VolumePct = ReadDouble(source, "volumePct", fallback.VolumePct),
        Mute = ReadBool(source, "mute", fallback.Mute),
        AutoAlign = ReadBool(source, "autoAlign", fallback.AutoAlign),
        DelayMs = ReadDouble(source, "delayMs", fallback.DelayMs),
        TrimMs = ReadDouble(source, "trimMs", fallback.TrimMs),
        MeasuredLatencyMs = ReadNullableDouble(source, "measuredLatencyMs"),
        Enabled = ReadBool(source, "enabled", fallback.Enabled),
        Strategy = ReadNullableInt(source, "strategy")
    };

    private static string ReadString(JsonElement element, string name, string fallback) =>
        element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString() ?? fallback
            : fallback;

    private static double ReadDouble(JsonElement element, string name, double fallback) =>
        element.TryGetProperty(name, out var property) && property.TryGetDouble(out var value) ? value : fallback;

    private static double? ReadNullableDouble(JsonElement element, string name) =>
        element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number && property.TryGetDouble(out var value) ? value : null;

    private static int? ReadNullableInt(JsonElement element, string name) =>
        element.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.Number && property.TryGetInt32(out var value) ? value : null;

    private static bool ReadBool(JsonElement element, string name, bool fallback) =>
        element.TryGetProperty(name, out var property) && property.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? property.GetBoolean()
            : fallback;

    public void Save(AppSettings settings)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + ".tmp"; File.WriteAllText(temp, JsonSerializer.Serialize(settings, Options));
        if (File.Exists(path)) File.Move(temp, path, true); else File.Move(temp, path);
    }
}
