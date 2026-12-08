using DualWave.Core.Abstractions;
using NAudio.CoreAudioApi;
using DualWave.Windows.Interop;

namespace DualWave.Windows;

public sealed class DefaultDeviceService : IDefaultDeviceService
{
    public (string? Console, string? Multimedia) GetDefaults()
    {
        using var e = new MMDeviceEnumerator();
        string? Get(Role role) { try { using var d = e.GetDefaultAudioEndpoint(DataFlow.Render, role); return d.ID; } catch { return null; } }
        return (Get(Role.Console), Get(Role.Multimedia));
    }
    public bool SetDefault(string endpointId, out string? error) => Set(endpointId, endpointId, out error);
    public bool Restore((string? Console, string? Multimedia) defaults, out string? error)
    {
        var ok = true; error = null;
        if (defaults.Console is { Length: > 0 } c) ok &= PolicyConfig.SetDefaultEndpoint(c, Role.Console, out error);
        if (defaults.Multimedia is { Length: > 0 } m) ok &= PolicyConfig.SetDefaultEndpoint(m, Role.Multimedia, out error);
        return ok;
    }
    private static bool Set(string console, string multimedia, out string? error)
    {
        var a = PolicyConfig.SetDefaultEndpoint(console, Role.Console, out error);
        var b = PolicyConfig.SetDefaultEndpoint(multimedia, Role.Multimedia, out var second); error ??= second; return a && b;
    }
}
