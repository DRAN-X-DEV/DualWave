using System.Text.RegularExpressions;

namespace DualWave.Core.Abstractions;

public enum DeviceDisplayKind
{
    BuiltInSpeakers,
    BluetoothSpeaker,
    BluetoothHeadphones,
    Soundbar,
    UsbSpeaker,
    DisplayAudio,
    Other
}

/// <summary>Hardware facts used for classification. Names are deliberately excluded from this record.</summary>
public sealed record DeviceFacts(
    string? FormFactor = null,
    string? EnumeratorName = null,
    uint? BluetoothClassOfDevice = null,
    bool? HasBattery = null,
    bool IsConnected = true,
    bool IsRunning = false,
    string? Status = null);

/// <summary>The single device presentation model consumed by every DualWave screen.</summary>
public sealed record DeviceDisplay(
    string DisplayName,
    DeviceDisplayKind Kind,
    string Icon,
    string Subtitle,
    string Status,
    string FullName);

public static class DeviceDisplayInfo
{
    private static readonly string[] GenericTerms =
    [
        "headphones", "headphone", "headset", "earphones", "speakers", "speaker", "stereo",
        "hands-free", "hands free", "handsfree", "ag audio", "bluetooth", "audio",
        "kopfhörer", "kopfhorer", "lautsprecher", "haut-parleurs", "haut-parleur", "écouteurs", "ecouteurs", "casque",
        "altavoces", "altavoz", "auriculares", "auricular", "audífonos", "audifonos",
        "altoparlanti", "cuffie", "auricolari", "hoofdtelefoon", "luidsprekers"
    ];

    /// <summary>Words Windows adds in front of a model name that carry no product information.</summary>
    private static readonly string[] DescriptorTerms =
    [
        "device", "usb", "output", "input", "interface", "sound", "card", "digital"
    ];

    private static readonly string GenericPattern = string.Join("|", GenericTerms
        .OrderByDescending(x => x.Length)
        .Select(Regex.Escape));

    private static readonly string DescriptorPattern = string.Join("|", DescriptorTerms
        .OrderByDescending(x => x.Length)
        .Select(Regex.Escape));

    /// <summary>Classifies by form factor, enumerator and Bluetooth class of device, never by English name text.</summary>
    public static DeviceDisplay Describe(AudioEndpoint endpoint, DeviceFacts? facts = null, string? customName = null)
    {
        facts ??= new DeviceFacts(IsConnected: endpoint.IsActive);
        var cleaned = CleanWindowsName(endpoint.Name);
        var status = !string.IsNullOrWhiteSpace(facts.Status)
            ? facts.Status!
            : !facts.IsConnected || !endpoint.IsActive
                ? "Not connected"
                : facts.IsRunning ? "Connected" : "Ready";
        var (kind, name, subtitle, icon) = Classify(endpoint, facts, cleaned);
        if (!string.IsNullOrWhiteSpace(customName)) name = customName.Trim();
        if (string.IsNullOrWhiteSpace(name)) name = "Audio output";
        return new DeviceDisplay(name, kind, icon, subtitle, status, cleaned);
    }

    private static (DeviceDisplayKind Kind, string Name, string Subtitle, string Icon) Classify(
        AudioEndpoint endpoint, DeviceFacts facts, string cleaned)
    {
        if (endpoint.Kind == EndpointKind.Bluetooth)
        {
            var bluetoothKind = BluetoothKind(facts);
            var subtitle = bluetoothKind switch
            {
                DeviceDisplayKind.BluetoothHeadphones => "Bluetooth headphones",
                DeviceDisplayKind.Soundbar => "Bluetooth soundbar",
                _ => "Bluetooth speaker"
            };
            var icon = bluetoothKind == DeviceDisplayKind.BluetoothHeadphones ? "🎧" : "🔊";
            return (bluetoothKind, cleaned, subtitle, icon);
        }

        if (endpoint.Kind == EndpointKind.LaptopSpeaker)
        {
            var name = facts.HasBattery == true ? "This laptop" : "Built-in speakers";
            return (DeviceDisplayKind.BuiltInSpeakers, name, "Built-in output", "💻");
        }

        if (IsUsb(facts.EnumeratorName))
            return (DeviceDisplayKind.UsbSpeaker, cleaned, "USB speaker", "🔌");
        if (IsDisplayFormFactor(facts.FormFactor))
            return (DeviceDisplayKind.DisplayAudio, cleaned, "Display audio", "🖥");
        return (DeviceDisplayKind.Other, cleaned, "Audio output", "🔈");
    }

    public static DeviceDisplayKind BluetoothKind(DeviceFacts facts)
    {
        var formFactor = facts.FormFactor?.Trim() ?? "";
        if (formFactor.Equals("Soundbar", StringComparison.OrdinalIgnoreCase) ||
            formFactor.Equals("HomeTheater", StringComparison.OrdinalIgnoreCase) ||
            formFactor.Equals("Home Theater", StringComparison.OrdinalIgnoreCase))
            return DeviceDisplayKind.Soundbar;
        if (formFactor.Equals("Headphones", StringComparison.OrdinalIgnoreCase) ||
            formFactor.Equals("Headset", StringComparison.OrdinalIgnoreCase) ||
            formFactor.Equals("3", StringComparison.OrdinalIgnoreCase))
            return DeviceDisplayKind.BluetoothHeadphones;
        if (formFactor.Equals("Speakers", StringComparison.OrdinalIgnoreCase) ||
            formFactor.Equals("2", StringComparison.OrdinalIgnoreCase))
            return DeviceDisplayKind.BluetoothSpeaker;

        if (facts.BluetoothClassOfDevice is uint cod && (cod & 0x1F00) == 0x0400)
        {
            var minor = (cod >> 2) & 0x3F;
            if (minor is 0x01 or 0x05) return DeviceDisplayKind.BluetoothHeadphones;
            if (minor is 0x04) return DeviceDisplayKind.BluetoothSpeaker;
            if (minor is 0x0E) return DeviceDisplayKind.Soundbar;
        }
        return DeviceDisplayKind.BluetoothSpeaker;
    }

    /// <summary>Removes generic role words and wrappers only at the edges, preserving the model text.</summary>
    public static string CleanWindowsName(string windowsName)
    {
        var original = (windowsName ?? "").Trim();
        if (original.Length == 0) return original;
        var value = Regex.Replace(original, @"\s+", " ");

        // Windows names look like "Headphones (Model)", "Speakers (Realtek(R) Audio)", or
        // "USB Audio Device (Focusrite Scarlett)". When everything before the brackets is a
        // generic role word or a device descriptor, the brackets hold the model the user knows.
        // The bracket group runs from the first opener to the last closer so that nested
        // brackets such as "Realtek(R) Audio" survive intact.
        var bracket = Regex.Match(value, @"[\(\[](?<inner>.+)[\)\]]");
        if (bracket.Success)
        {
            var before = value[..bracket.Index];
            var after = value[(bracket.Index + bracket.Length)..];
            if (IsNoiseOnly(before))
            {
                var inner = bracket.Groups["inner"].Value.Trim();
                // A trailing " Stereo" or " Hands-Free" outside the brackets is still noise.
                value = IsNoiseOnly(after) || after.Length == 0 ? inner : $"{inner} {after.Trim()}";
            }
        }

        value = Regex.Replace(value, $@"^(?:(?:{GenericPattern})[\s:,_\-]+)+", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        // Only strip a trailing generic word when the model is not written across a bracket,
        // so "Realtek(R) Audio" keeps its "Audio" while "Croma Hands-Free AG Audio" loses it.
        if (!value.Contains('(') && !value.Contains('['))
            value = Regex.Replace(value, $@"(?:[\s:,_\-]+(?:{GenericPattern}))+$", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        value = Regex.Replace(value, $@"[\(\[]\s*(?:{GenericPattern})\s*[\)\]]", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        value = value.Trim().Trim('(', ')', '[', ']').Trim();
        return value.Length == 0 ? original : value;
    }

    /// <summary>True when every word is a generic role word or a device descriptor, so no model text is lost.</summary>
    private static bool IsNoiseOnly(string value)
    {
        var text = value.Trim();
        if (text.Length == 0) return true;
        var tokens = text.Split(new[] { ' ', '\t', ',', ':', '_', '-' }, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0) return true;
        var noise = $@"(?:{GenericPattern})|(?:{DescriptorPattern})";
        return tokens.All(token =>
            Regex.IsMatch(token, $@"^(?:{noise})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
    }

    private static bool IsUsb(string? enumeratorName) =>
        !string.IsNullOrWhiteSpace(enumeratorName) && enumeratorName.Contains("USB", StringComparison.OrdinalIgnoreCase);

    private static bool IsDisplayFormFactor(string? formFactor) =>
        formFactor is not null && (formFactor.Equals("DigitalDisplay", StringComparison.OrdinalIgnoreCase) ||
            formFactor.Equals("Television", StringComparison.OrdinalIgnoreCase) ||
            formFactor.Equals("Monitor", StringComparison.OrdinalIgnoreCase));
}
