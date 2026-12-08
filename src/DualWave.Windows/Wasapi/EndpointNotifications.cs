using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace DualWave.Windows.Wasapi;

public sealed class EndpointNotifications : IMMNotificationClient, IDisposable
{
    private readonly MMDeviceEnumerator _enumerator = new();
    public EndpointNotifications() => _enumerator.RegisterEndpointNotificationCallback(this);
    public event Action<string, DeviceState>? DeviceStateChanged;
    public event Action<DataFlow, Role, string>? DefaultDeviceChanged;
    public event Action<string>? DeviceRemoved;
    public void OnDeviceStateChanged(string deviceId, DeviceState newState) => DeviceStateChanged?.Invoke(deviceId, newState);
    public void OnDeviceAdded(string pwstrDeviceId) { }
    public void OnDeviceRemoved(string deviceId) => DeviceRemoved?.Invoke(deviceId);
    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId) => DefaultDeviceChanged?.Invoke(flow, role, defaultDeviceId);
    public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key) { }
    public void Dispose() { _enumerator.UnregisterEndpointNotificationCallback(this); _enumerator.Dispose(); }
}
