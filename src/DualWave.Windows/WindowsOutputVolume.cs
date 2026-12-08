using NAudio.CoreAudioApi;

namespace DualWave.Windows;

public static class WindowsOutputVolume
{
    public static (double Percent, bool Muted) Read(string? endpointId = null) =>
        Access(endpointId, volume => (100d * volume.MasterVolumeLevelScalar, volume.Mute));

    public static void SetLevel(string? endpointId, double percent) =>
        Access(endpointId, volume => volume.MasterVolumeLevelScalar = (float)Math.Clamp(percent / 100, 0, 1));

    public static void SetMute(string? endpointId, bool muted) =>
        Access(endpointId, volume => volume.Mute = muted);

    private static T Access<T>(string? endpointId, Func<AudioEndpointVolume, T> action)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var device = endpointId is null
            ? enumerator.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia)
            : enumerator.GetDevice(endpointId);
        return action(device.AudioEndpointVolume);
    }
}
