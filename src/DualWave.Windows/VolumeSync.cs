using NAudio.CoreAudioApi;

namespace DualWave.Windows;

/// <summary>Endpoint-volume bridge. Callbacks are forwarded to the control actor by the host.</summary>
public sealed class VolumeSync : IDisposable
{
    private readonly MMDevice _device;
    private long _lastAppWrite;
    public VolumeSync(string endpointId)
    {
        var enumerator = new MMDeviceEnumerator(); _device = enumerator.GetDevice(endpointId); enumerator.Dispose();
        _device.AudioEndpointVolume.OnVolumeNotification += OnVolumeNotification;
    }
    public event Action<float, bool>? VolumeChanged;
    public float Volume => _device.AudioEndpointVolume.MasterVolumeLevelScalar;
    public bool Muted => _device.AudioEndpointVolume.Mute;
    public void Set(float scalar, bool mute)
    {
        _lastAppWrite = Environment.TickCount64; _device.AudioEndpointVolume.MasterVolumeLevelScalar = Math.Clamp(scalar, 0, 1); _device.AudioEndpointVolume.Mute = mute;
    }
    private void OnVolumeNotification(AudioVolumeNotificationData data)
    {
        if (Environment.TickCount64 - Volatile.Read(ref _lastAppWrite) < 100) return;
        VolumeChanged?.Invoke(data.MasterVolume, data.Muted);
    }
    public void Dispose() { _device.AudioEndpointVolume.OnVolumeNotification -= OnVolumeNotification; _device.Dispose(); }
}
