using Microsoft.Win32;

namespace DualWave.Windows.Lifecycle;

/// <summary>HKCU Run-key registration. The key path is injectable so tests can use a temporary key.</summary>
public sealed class AutostartRegistration
{
    public const string DefaultKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string DefaultValueName = "DualWave";

    private readonly string _keyPath;
    private readonly string _valueName;

    public AutostartRegistration(string keyPath = DefaultKeyPath, string valueName = DefaultValueName)
    {
        _keyPath = keyPath;
        _valueName = valueName;
    }

    public void Apply(bool enabled, string exePath, string arguments = "--tray")
    {
        using var key = Registry.CurrentUser.OpenSubKey(_keyPath, writable: true)
                        ?? Registry.CurrentUser.CreateSubKey(_keyPath);
        if (enabled)
        {
            if (string.IsNullOrWhiteSpace(exePath))
                throw new InvalidOperationException("The DualWave executable path is unavailable.");
            key.SetValue(_valueName, $"\"{exePath}\" {arguments}".TrimEnd());
        }
        else
        {
            key.DeleteValue(_valueName, throwOnMissingValue: false);
        }
    }

    public string? Read()
    {
        using var key = Registry.CurrentUser.OpenSubKey(_keyPath, writable: false);
        return key?.GetValue(_valueName) as string;
    }

    public bool IsEnabledFor(string exePath)
    {
        var value = Read();
        return !string.IsNullOrWhiteSpace(value) &&
               value.Contains($"\"{exePath}\"", StringComparison.OrdinalIgnoreCase);
    }
}
