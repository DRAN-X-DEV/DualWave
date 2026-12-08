using System.Runtime.InteropServices;
using System.Text;
using DualWave.Core.Abstractions;
using NAudio.CoreAudioApi;

namespace DualWave.Windows.Wasapi;

public sealed class EndpointCatalog : IEndpointCatalog
{
    private static readonly object BluetoothNameLock = new();
    private static HashSet<string>? _bluetoothNames;
    private static long _bluetoothNamesAt;
    private static readonly long BluetoothNameTtlMs = 300_000;

    public IReadOnlyList<AudioEndpoint> GetRenderEndpoints() => Enumerate(DataFlow.Render);
    public IReadOnlyList<AudioEndpoint> GetRenderEndpoints(out IReadOnlyDictionary<string, DeviceFacts> facts)
    {
        var collected = new Dictionary<string, DeviceFacts>(StringComparer.OrdinalIgnoreCase);
        var endpoints = Enumerate(DataFlow.Render, collected);
        facts = collected;
        return endpoints;
    }

    /// <summary>Active-only catalog for sub-second display refreshes; never performs the all-device scan.</summary>
    public IReadOnlyList<AudioEndpoint> GetActiveRenderEndpoints(out IReadOnlyDictionary<string, DeviceFacts> facts)
    {
        var collected = new Dictionary<string, DeviceFacts>(StringComparer.OrdinalIgnoreCase);
        var endpoints = Enumerate(DataFlow.Render, collected, activeOnlyCheap: true);
        facts = collected;
        return endpoints;
    }

    public IReadOnlyList<AudioEndpoint> GetCaptureEndpoints() => Enumerate(DataFlow.Capture);
    public IReadOnlyList<RenderEndpointDiagnostic> GetRenderEndpointDiagnostics() => EnumerateRenderDiagnostics();

    /// <summary>
    /// Cheap poll used by the tray host. It reads only the active render endpoints and never
    /// triggers the expensive all-devices Bluetooth-name scan.
    /// </summary>
    public AudioEndpoint? FindActiveBluetoothRenderEndpoint()
    {
        using var enumerator = new MMDeviceEnumerator();
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active);
        var bluetoothNames = CachedBluetoothNames();
        foreach (var device in devices)
        {
            try
            {
                var name = device.FriendlyName;
                var descriptor = new EndpointDescriptor(device.ID, name,
                    GetProperty(device, PropertyKeys.PKEY_Device_InstanceId), GetEnumeratorName(device), 0, 0);
                if (EndpointClassifier.IsHandsFree(descriptor)) continue;
                if (!EndpointClassifier.IsBluetooth(descriptor) && !bluetoothNames.Contains(name)) continue;
                using var client = device.AudioClient;
                var format = client.MixFormat;
                return new AudioEndpoint(device.ID, name, EndpointKind.Bluetooth,
                    new AudioFormat(format.SampleRate, format.Channels), true);
            }
            catch (Exception) { }
            finally { device.Dispose(); }
        }
        return null;
    }

    private static HashSet<string> CachedBluetoothNames()
    {
        lock (BluetoothNameLock)
        {
            return _bluetoothNames is not null && Environment.TickCount64 - _bluetoothNamesAt < BluetoothNameTtlMs
                ? new HashSet<string>(_bluetoothNames, StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>Drops the cached Bluetooth-name set after the user changes devices.</summary>
    public static void InvalidateCache()
    {
        lock (BluetoothNameLock) { _bluetoothNames = null; _bluetoothNamesAt = 0; }
    }

    private static IReadOnlyList<AudioEndpoint> Enumerate(DataFlow flow,
        Dictionary<string, DeviceFacts>? collectedFacts = null, bool activeOnlyCheap = false)
    {
        using var enumerator = new MMDeviceEnumerator();
        var devices = enumerator.EnumerateAudioEndPoints(flow, DeviceState.Active);
        var bluetoothNames = flow != DataFlow.Render
            ? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            : activeOnlyCheap ? CachedBluetoothNames() : GetBluetoothRenderNames(enumerator);
        var defaultId = flow == DataFlow.Render ? GetDefaultRenderId(enumerator) : null;
        var result = new List<AudioEndpoint>(devices.Count);
        foreach (var device in devices)
        {
            try
            {
                using var client = device.AudioClient;
                var format = client.MixFormat;
                var name = device.FriendlyName;
                var descriptor = Describe(device, format.SampleRate, format.Channels, defaultId, bluetoothNames);
                if (EndpointClassifier.IsHandsFree(descriptor)) continue;
                collectedFacts?.TryAdd(device.ID, new DeviceFacts(
                    FormFactor: descriptor.FormFactor,
                    EnumeratorName: descriptor.EnumeratorName,
                    IsConnected: device.State == DeviceState.Active));
                var classification = EndpointClassifier.Classify(descriptor, bluetoothNames.Contains(name));
                result.Add(new AudioEndpoint(device.ID, name, classification.Kind, new AudioFormat(format.SampleRate, format.Channels), device.State == DeviceState.Active));
            }
            catch (Exception)
            {
                // An active endpoint that cannot expose a mix format is not safe to open. The verbose
                // diagnostics command reports the exact error instead of hiding it.
            }
            finally { device.Dispose(); }
        }
        return result;
    }

    private static HashSet<string> GetBluetoothRenderNames(MMDeviceEnumerator enumerator)
    {
        var now = Environment.TickCount64;
        lock (BluetoothNameLock)
        {
            if (_bluetoothNames is not null && now - _bluetoothNamesAt < BluetoothNameTtlMs)
                return new HashSet<string>(_bluetoothNames, StringComparer.OrdinalIgnoreCase);
        }

        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.All);
            foreach (var device in devices)
            {
                try
                {
                    // Reading FriendlyName on phantom endpoints is very slow on some Realtek/Intel
                    // systems. Only endpoints with Bluetooth metadata can contribute a Bluetooth name.
                    var instanceId = GetProperty(device, PropertyKeys.PKEY_Device_InstanceId);
                    var enumeratorName = GetEnumeratorName(device);
                    var descriptor = new EndpointDescriptor(device.ID, "", instanceId, enumeratorName, 0, 0);
                    if (!EndpointClassifier.IsBluetooth(descriptor)) continue;
                    var name = device.FriendlyName;
                    if (!string.IsNullOrWhiteSpace(name)) names.Add(name);
                }
                finally { device.Dispose(); }
            }
        }
        catch (Exception) { }

        lock (BluetoothNameLock)
        {
            _bluetoothNames = names;
            _bluetoothNamesAt = Environment.TickCount64;
        }
        return new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<RenderEndpointDiagnostic> EnumerateRenderDiagnostics()
    {
        using var enumerator = new MMDeviceEnumerator();
        var devices = enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.All);
        var bluetoothNames = GetBluetoothRenderNames(enumerator);
        var defaultId = GetDefaultRenderId(enumerator);
        var result = new List<RenderEndpointDiagnostic>(devices.Count);
        foreach (var device in devices)
        {
            string format = "unavailable";
            double? defaultPeriodMs = null;
            double? minimumPeriodMs = null;
            string? audioError = null;
            var rate = 0;
            var channels = 0;
            try
            {
                using var client = device.AudioClient;
                var mixFormat = client.MixFormat;
                format = mixFormat.ToString();
                rate = mixFormat.SampleRate;
                channels = mixFormat.Channels;
                defaultPeriodMs = client.DefaultDevicePeriod / 10_000.0;
                minimumPeriodMs = client.MinimumDevicePeriod / 10_000.0;
            }
            catch (Exception ex) { audioError = $"0x{ex.HResult:X8}: {ex.Message}"; }

            var name = device.FriendlyName;
            var instanceId = GetDeviceInstanceId(device, name, bluetoothNames);
            var enumeratorName = GetEnumeratorName(device);
            var descriptor = new EndpointDescriptor(device.ID, name, instanceId, enumeratorName, rate, channels, device.ID == defaultId);
            var classification = EndpointClassifier.Classify(descriptor, bluetoothNames.Contains(name));
            result.Add(new RenderEndpointDiagnostic(device.ID, name, instanceId, enumeratorName,
                device.State.ToString(), format, defaultPeriodMs, minimumPeriodMs, audioError,
                classification.Kind.ToString(), classification.IsOffered, classification.Reason));
            device.Dispose();
        }
        return result;
    }

    private static EndpointDescriptor Describe(MMDevice device, int rate, int channels, string? defaultId, HashSet<string> bluetoothNames)
    {
        var name = device.FriendlyName;
        return new(device.ID, name, GetDeviceInstanceId(device, name, bluetoothNames), GetEnumeratorName(device), rate, channels, device.ID == defaultId, GetFormFactor(device));
    }

    private static string GetFormFactor(MMDevice device) => GetProperty(device, FormFactorKey);

    private static string? GetDefaultRenderId(MMDeviceEnumerator enumerator)
    {
        try { using var device = enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); return device.ID; }
        catch (Exception) { return null; }
    }

    private static readonly PropertyKey EnumeratorNameKey = new(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 24);
    private static readonly PropertyKey FormFactorKey = new(new Guid("B3F8FA53-0004-438E-9003-51A46E139BFC"), 3);

    private static string GetEnumeratorName(MMDevice device) => GetProperty(device, EnumeratorNameKey);

    private static string GetDeviceInstanceId(MMDevice device, string name, HashSet<string> bluetoothNames)
    {
        var endpointInstanceId = $@"SWD\MMDEVAPI\{device.ID}";
        var instanceId = GetProperty(device, PropertyKeys.PKEY_Device_InstanceId);
        if (!string.IsNullOrWhiteSpace(instanceId) && !instanceId.StartsWith(@"SWD\MMDEVAPI", StringComparison.OrdinalIgnoreCase))
            return instanceId;
        // The PnP walk is slow and is only needed for Intel SST A2DP-offload endpoints, which have
        // an MMDEVAPI instance ID but share the friendly name of a Bluetooth endpoint.
        if (bluetoothNames.Contains(name))
        {
            var bluetoothParentId = DeviceInstanceTree.TryFindBluetoothParent(endpointInstanceId);
            if (!string.IsNullOrWhiteSpace(bluetoothParentId)) return bluetoothParentId;
        }
        return !string.IsNullOrWhiteSpace(instanceId) ? instanceId : endpointInstanceId;
    }

    private static string GetProperty(MMDevice device, PropertyKey key)
    {
        try { return device.Properties.Contains(key) ? device.Properties[key].Value?.ToString() ?? "" : ""; }
        catch { return ""; }
    }
}

public sealed record RenderEndpointDiagnostic(string Id, string FriendlyName, string DeviceInstanceId, string EnumeratorName,
    string State, string MixFormat, double? DefaultPeriodMs, double? MinimumPeriodMs, string? AudioClientError,
    string Classification, bool Offered, string ClassificationReason);

internal static class DeviceInstanceTree
{
    private const int Success = 0;

    public static string? TryFindBluetoothParent(string endpointInstanceId)
    {
        if (CM_Locate_DevNodeW(out var node, endpointInstanceId, 0) != Success) return null;
        for (var level = 0; level < 16; level++)
        {
            var current = GetDeviceId(node);
            if (current is null) return null;
            if (current.Contains("BTH", StringComparison.OrdinalIgnoreCase)) return current;
            if (CM_Get_Parent(out var parent, node, 0) != Success) return null;
            node = parent;
        }
        return null;
    }

    private static string? GetDeviceId(uint node)
    {
        if (CM_Get_Device_ID_Size(out var size, node, 0) != Success || size == 0) return null;
        var buffer = new StringBuilder(checked((int)size + 1));
        return CM_Get_Device_IDW(node, buffer, (uint)buffer.Capacity, 0) == Success ? buffer.ToString() : null;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")]
    private static extern int CM_Locate_DevNodeW(out uint deviceInstance, string deviceId, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Parent")]
    private static extern int CM_Get_Parent(out uint parentDeviceInstance, uint deviceInstance, uint flags);

    [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_Device_ID_Size")]
    private static extern int CM_Get_Device_ID_Size(out uint length, uint deviceInstance, uint flags);

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_IDW")]
    private static extern int CM_Get_Device_IDW(uint deviceInstance, StringBuilder buffer, uint bufferLength, uint flags);
}
