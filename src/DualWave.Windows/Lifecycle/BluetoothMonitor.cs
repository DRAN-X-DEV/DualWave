using System.Globalization;
using System.Text.RegularExpressions;
using DualWave.Windows.Wasapi;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace DualWave.Windows.Lifecycle;

/// <summary>
/// Best-effort Bluetooth monitor: maps a render endpoint to its Bluetooth device, follows
/// connection status, reads the battery property when the device exposes it, and can ask
/// Windows to reconnect before the renderer retries. Never required for audio playback.
/// </summary>
public sealed partial class BluetoothMonitor : IDisposable
{
    private const string BatteryPropertyKey = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";

    private readonly string _endpointId;
    private readonly EndpointCatalog _catalog = new();
    private readonly Timer _batteryTimer;
    private BluetoothDevice? _device;
    private int _started;
    private int _disposed;

    public BluetoothMonitor(string endpointId)
    {
        _endpointId = endpointId;
        _batteryTimer = new Timer(_ => _ = RefreshBatteryAsync(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public int? BatteryPercent { get; private set; }
    public bool? IsConnected { get; private set; }
    public string? LastError { get; private set; }
    public event Action? Changed;

    public string StatusText => IsConnected switch
    {
        true => "Connected",
        false => "Disconnected",
        _ => "Status unavailable"
    };

    public async Task StartAsync()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0 || Volatile.Read(ref _disposed) != 0) return;
        try
        {
            var diagnostics = await Task.Run(() => _catalog.GetRenderEndpointDiagnostics()).ConfigureAwait(false);
            var instanceId = diagnostics
                .FirstOrDefault(x => x.Id.Equals(_endpointId, StringComparison.OrdinalIgnoreCase))
                ?.DeviceInstanceId;
            var address = BluetoothAddress.Parse(instanceId);
            if (address is null)
            {
                LastError = "No Bluetooth address in the endpoint instance ID.";
                return;
            }

            _device = await BluetoothDevice.FromBluetoothAddressAsync(address.Value);
            if (_device is null)
            {
                LastError = "Windows did not return a Bluetooth device for this endpoint.";
                return;
            }

            _device.ConnectionStatusChanged += OnConnectionStatusChanged;
            IsConnected = _device.ConnectionStatus == BluetoothConnectionStatus.Connected;
            await RefreshBatteryAsync().ConfigureAwait(false);
            _batteryTimer.Change(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(1));
            RaiseChanged();
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
            RaiseChanged();
        }
    }

    /// <summary>Asks Windows to connect by querying RFCOMM services without using the cache.</summary>
    public async Task<bool> TryTriggerConnectionAsync()
    {
        if (_device is null) return false;
        try
        {
            await _device.GetRfcommServicesAsync(BluetoothCacheMode.Uncached);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task RefreshBatteryAsync()
    {
        var device = _device;
        if (device is null || Volatile.Read(ref _disposed) != 0) return;
        try
        {
            var information = device.DeviceInformation;
            if (information is null) return;
            DeviceInformation? requested = null;
            try
            {
                requested = await DeviceInformation.CreateFromIdAsync(information.Id, [BatteryPropertyKey]);
            }
            catch { }

            var percent = ReadBattery(requested) ?? ReadBattery(information);
            if (percent == BatteryPercent) return;
            BatteryPercent = percent;
            RaiseChanged();
        }
        catch (Exception ex)
        {
            LastError = ex.Message;
        }
    }

    private static int? ReadBattery(DeviceInformation? information)
    {
        if (information?.Properties is null) return null;
        try
        {
            foreach (var property in information.Properties)
            {
                if (!property.Key.Contains("104EA319", StringComparison.OrdinalIgnoreCase)) continue;
                var value = property.Value;
                var number = value switch
                {
                    byte b => b,
                    sbyte sb => sb,
                    short s => s,
                    ushort us => us,
                    int i => i,
                    uint ui => (long)ui,
                    long l => l,
                    ulong ul => (long)ul,
                    string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
                    _ => -1
                };
                if (number is >= 0 and <= 100) return (int)number;
            }
        }
        catch { }
        return null;
    }

    private void OnConnectionStatusChanged(BluetoothDevice sender, object args)
    {
        IsConnected = sender.ConnectionStatus == BluetoothConnectionStatus.Connected;
        RaiseChanged();
        if (IsConnected == true) _ = RefreshBatteryAsync();
    }

    private void RaiseChanged()
    {
        try { Changed?.Invoke(); } catch { }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        _batteryTimer.Dispose();
        if (_device is not null)
        {
            try { _device.ConnectionStatusChanged -= OnConnectionStatusChanged; } catch { }
            _device.Dispose();
            _device = null;
        }
    }
}

/// <summary>Extracts the 12-hex-digit Bluetooth address from a Windows device instance ID.</summary>
public static partial class BluetoothAddress
{
    public static ulong? Parse(string? deviceInstanceId)
    {
        if (string.IsNullOrWhiteSpace(deviceInstanceId)) return null;
        // Only real Bluetooth device instance IDs carry an address. MMDEVAPI GUIDs contain
        // arbitrary hex runs that must never be mistaken for one.
        if (!deviceInstanceId.StartsWith("BTHENUM\\", StringComparison.OrdinalIgnoreCase) &&
            !deviceInstanceId.StartsWith("BTHLE\\", StringComparison.OrdinalIgnoreCase) &&
            !deviceInstanceId.StartsWith("BTHHFENUM\\", StringComparison.OrdinalIgnoreCase))
            return null;
        var matches = AddressPattern().Matches(deviceInstanceId);
        if (matches.Count == 0) return null;
        var text = matches[^1].Value;
        return ulong.TryParse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var address)
            ? address
            : null;
    }

    [GeneratedRegex("(?<![0-9A-Fa-f])[0-9A-Fa-f]{12}(?![0-9A-Fa-f])", RegexOptions.CultureInvariant)]
    private static partial Regex AddressPattern();
}
