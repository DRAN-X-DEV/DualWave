using System.IO;
using System.Text;
using DualWave.Core.Abstractions;
using DualWave.Core.Settings;
using DualWave.Windows;
using DualWave.Windows.Lifecycle;
using DualWave.Windows.Wasapi;

namespace DualWave.App.Services;

/// <summary>Read-only endpoint and lifecycle report used by <c>--diagnostics</c>.</summary>
public static class DiagnosticsReport
{
    public static string Build()
    {
        var text = new StringBuilder();
        text.AppendLine($"DualWave {ProductInfo.Version}");
        text.AppendLine($"Windows build: {Environment.OSVersion.Version.Build}");
        text.AppendLine();

        var catalog = new EndpointCatalog();
        var render = catalog.GetRenderEndpoints();
        var capture = catalog.GetCaptureEndpoints();
        var diagnostics = catalog.GetRenderEndpointDiagnostics().ToDictionary(x => x.Id, StringComparer.OrdinalIgnoreCase);

        text.AppendLine("Render endpoints:");
        for (var i = 0; i < render.Count; i++)
        {
            var endpoint = render[i];
            diagnostics.TryGetValue(endpoint.Id, out var detail);
            text.AppendLine("  " + DiagnosticsPrivacy.DescribeRenderEndpoint(i, endpoint));
            text.AppendLine($"    format={endpoint.Format.SampleRate} Hz, {endpoint.Format.Channels} ch" +
                            (detail is null ? "" : $" | state={detail.State} | classification={detail.Classification} offered={detail.Offered}"));
        }

        text.AppendLine();
        text.AppendLine("Capture endpoints:");
        for (var i = 0; i < capture.Count; i++)
        {
            var endpoint = capture[i];
            text.AppendLine($"  Input {i + 1}: {endpoint.Kind} | {endpoint.Format.SampleRate} Hz, {endpoint.Format.Channels} ch | active={endpoint.IsActive}");
        }

        var defaults = new DefaultDeviceService();
        var (console, multimedia) = defaults.GetDefaults();
        text.AppendLine();
        text.AppendLine($"Windows default console set: {!string.IsNullOrWhiteSpace(console)}");
        text.AppendLine($"Windows default multimedia set: {!string.IsNullOrWhiteSpace(multimedia)}");

        var root = DualWave.Core.Settings.ProductPaths.DataDirectory;
        var settingsPath = Path.Combine(root, "settings.json");
        try
        {
            var settings = new SettingsStore(settingsPath).Load();
            text.AppendLine();
            text.AppendLine($"Saved preset: {settings.Preset}; master {settings.MasterVolumePct:0}% mute={settings.MasterMute}");
            text.AppendLine($"Keep cable as default: {settings.KeepCableAsDefault}; start with Windows: {settings.StartWithWindows}; close to tray: {settings.CloseToTray}");
            for (var i = 0; i < settings.Outputs.Count; i++)
            {
                var output = settings.Outputs[i];
                text.AppendLine($"  {output.Slot}: role={output.Role} volume={output.VolumePct:0}% mute={output.Mute} " +
                                $"delay={output.DelayMs:0} ms trim={output.TrimMs:+0;-0;0} ms measured={output.MeasuredLatencyMs?.ToString("0.0") ?? "—"} " +
                                $"strategy={(output.Strategy is null ? "auto" : $"S{output.Strategy}")}");
            }
            text.AppendLine($"Measured A/V lag: {settings.MeasuredAvLagMs?.ToString("0") ?? "—"} ms");
        }
        catch (Exception)
        {
            text.AppendLine("Settings could not be read.");
        }

        var recovery = new DefaultDeviceRecovery(defaults, root);
        text.AppendLine();
        text.AppendLine($"running.lock: {(recovery.HasPendingRecovery ? "PRESENT (crash recovery pending)" : "absent")}");
        var snapshot = recovery.ReadSnapshot();
        text.AppendLine(snapshot is null
            ? "defaults.snapshot.json: absent"
            : $"defaults.snapshot.json: present; console saved={!string.IsNullOrWhiteSpace(snapshot.Console)}; multimedia saved={!string.IsNullOrWhiteSpace(snapshot.Multimedia)}; captured={snapshot.CapturedAt:O}");

        return text.ToString();
    }
}
