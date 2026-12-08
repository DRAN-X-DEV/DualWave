namespace DualWave.Core.Abstractions;

/// <summary>Raw endpoint facts used for classification. Kept platform-neutral so the rules are testable without hardware.</summary>
public readonly record struct EndpointDescriptor(
    string Id,
    string Name,
    string DeviceInstanceId,
    string EnumeratorName,
    int SampleRate,
    int Channels,
    bool IsDefaultRender = false,
    string? FormFactor = null);

/// <summary>Result of the v2 endpoint rules. <see cref="IsOffered"/> means the endpoint may be used as an audible output.</summary>
public readonly record struct EndpointClassification(EndpointKind Kind, bool IsOffered, string Reason);

public static class EndpointClassifier
{
    public static bool IsBluetooth(in EndpointDescriptor endpoint) =>
        Contains(endpoint.DeviceInstanceId, "BTH") || Contains(endpoint.EnumeratorName, "BTH");

    /// <summary>Hands-Free (HFP) endpoints are never opened and never used as a Bluetooth microphone.</summary>
    public static bool IsHandsFree(in EndpointDescriptor endpoint) =>
        Contains(endpoint.DeviceInstanceId, "BTHHFENUM") ||
        Contains(endpoint.EnumeratorName, "BTHHFENUM") ||
        Contains(endpoint.Name, "Hands-Free") ||
        Contains(endpoint.Name, "Hands Free") ||
        (IsBluetooth(endpoint) && endpoint.Channels == 1 && endpoint.SampleRate <= 16_000);

    public static bool IsVirtualCable(in EndpointDescriptor endpoint) =>
        Contains(endpoint.Name, "CABLE") || Contains(endpoint.Name, "VB-Audio");

    /// <summary>
    /// Applies the v3 classification order: HFP exclusion, virtual cable, Bluetooth, laptop speakers
    /// (form factor speakers/headphones, not digital display), default non-Bluetooth/non-display
    /// endpoint, then USB only when nothing else exists.
    /// </summary>
    /// <param name="bluetoothNameMatch">
    /// True when another endpoint with the same friendly name was identified as Bluetooth. This covers
    /// Intel SST A2DP-offload endpoints whose device instance is INTELAUDIO rather than BTHENUM.
    /// </param>
    public static EndpointClassification Classify(in EndpointDescriptor endpoint, bool bluetoothNameMatch = false)
    {
        if (IsHandsFree(endpoint))
            return new(EndpointKind.Other, false, "Hands-Free (HFP) endpoint; never opened");
        if (IsVirtualCable(endpoint))
            return new(EndpointKind.VirtualCable, false, "virtual cable; capture only");
        if (IsBluetooth(endpoint) || bluetoothNameMatch)
            return new(EndpointKind.Bluetooth, true, "Bluetooth A2DP");
        if (IsUsb(endpoint)) return new(EndpointKind.Other, true, "USB playback");
        if (IsDisplay(endpoint)) return new(EndpointKind.Other, true, "display playback");
        if (IsLaptopSpeaker(endpoint)) return new(EndpointKind.LaptopSpeaker, true, "local speakers");
        return new(EndpointKind.Other, true, "Windows playback endpoint");
    }

    /// <summary>Laptop speaker: a physical speakers/headphones form factor that is not a display.
    /// Falls back to a name-based check when the form-factor property is unavailable.</summary>
    public static bool IsLaptopSpeaker(in EndpointDescriptor endpoint)
    {
        if (!IsDisplay(endpoint) && IsSpeakersOrHeadphonesFormFactor(endpoint.FormFactor))
            return true;
        // Fallback: a non-display, non-Bluetooth, non-virtual-cable endpoint whose name
        // contains "Speakers" is treated as the laptop/desktop speaker.
        if (!IsDisplay(endpoint) && !IsBluetooth(endpoint) && !IsVirtualCable(endpoint)
            && Contains(endpoint.Name, "Speakers"))
            return true;
        return false;
    }

    /// <summary>Display-class audio that should not be offered as a laptop speaker.</summary>
    public static bool IsDisplay(in EndpointDescriptor endpoint) =>
        Contains(endpoint.Name, "HDMI") || Contains(endpoint.Name, "DisplayPort")
        || Contains(endpoint.Name, "NVIDIA") || Contains(endpoint.Name, "AMD");

    /// <summary>USB audio endpoints: offered only as a last resort.</summary>
    public static bool IsUsb(in EndpointDescriptor endpoint) =>
        Contains(endpoint.EnumeratorName, "USB") || Contains(endpoint.DeviceInstanceId, "USB");

    /// <summary>Form factors that indicate a physical laptop/desktop speaker or headphones.</summary>
    public static bool IsSpeakersOrHeadphonesFormFactor(string? formFactor)
    {
        if (string.IsNullOrWhiteSpace(formFactor)) return false;
        var f = formFactor.Trim();
        return f.Equals("Speakers", StringComparison.OrdinalIgnoreCase)
            || f.Equals("Headphones", StringComparison.OrdinalIgnoreCase)
            || f.Equals("Headset", StringComparison.OrdinalIgnoreCase)
            || f.Equals("2", StringComparison.OrdinalIgnoreCase)   // Windows MMDeviceAPI form factor: Speakers
            || f.Equals("3", StringComparison.OrdinalIgnoreCase);   // Windows MMDeviceAPI form factor: Headphones
    }

    private static bool Contains(string value, string term) => value.Contains(term, StringComparison.OrdinalIgnoreCase);
}
