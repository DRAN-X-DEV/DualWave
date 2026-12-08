namespace DualWave.Core.Abstractions;

/// <summary>One selectable output: the endpoint plus the hardware facts used to present it.</summary>
public sealed record DeviceCandidate(
    AudioEndpoint Endpoint,
    DeviceFacts Facts,
    string DisplayName,
    DeviceDisplayKind Kind);

/// <summary>
/// Chooses which endpoints DualWave drives. Kept in Core so every rule can be tested with
/// fake endpoint lists instead of real hardware.
/// </summary>
public static class DeviceSelection
{
    /// <summary>True when the endpoint can be used as an audible output (never a cable or HFP).</summary>
    public static bool IsSelectable(AudioEndpoint endpoint) =>
        endpoint.Kind != EndpointKind.VirtualCable &&
        !string.IsNullOrWhiteSpace(endpoint.Id) &&
        endpoint.IsActive;

    /// <summary>Built-in speakers of the machine: the laptop slot, never a Bluetooth device.</summary>
    public static bool IsBuiltIn(AudioEndpoint endpoint) =>
        endpoint.Kind == EndpointKind.LaptopSpeaker;

    /// <summary>Bluetooth outputs that can be driven, excluding Hands-Free entries.</summary>
    public static bool IsBluetoothOutput(AudioEndpoint endpoint) =>
        endpoint.Kind == EndpointKind.Bluetooth &&
        !endpoint.Name.Contains("Hands-Free", StringComparison.OrdinalIgnoreCase) &&
        !endpoint.Name.Contains("Hands Free", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Picks the built-in output for the laptop slot. A saved choice wins; otherwise the
    /// classified laptop speaker wins; otherwise any non-Bluetooth output is used.
    /// </summary>
    public static AudioEndpoint? ChooseBuiltIn(
        IReadOnlyList<AudioEndpoint> endpoints,
        string? savedId)
    {
        var selectable = endpoints.Where(IsSelectable).ToArray();
        if (selectable.Length == 0) return null;

        var saved = Find(selectable, savedId);
        if (saved is not null && !IsBluetoothOutput(saved.Value)) return saved;

        return Find(selectable, x => IsBuiltIn(x))
            ?? Find(selectable, x => !IsBluetoothOutput(x))
            ?? Find(selectable, _ => true);
    }

    /// <summary>
    /// Picks the Bluetooth output. A saved choice wins; otherwise the current Windows default
    /// is preferred; otherwise the first available Bluetooth output is used.
    /// </summary>
    public static AudioEndpoint? ChooseBluetooth(
        IReadOnlyList<AudioEndpoint> endpoints,
        string? savedId,
        string? windowsDefaultId)
    {
        var bluetooth = endpoints.Where(x => IsSelectable(x) && IsBluetoothOutput(x)).ToArray();
        if (bluetooth.Length == 0) return null;

        var saved = Find(bluetooth, savedId);
        if (saved is not null) return saved;

        return Find(bluetooth, x => x.Id.Equals(windowsDefaultId, StringComparison.OrdinalIgnoreCase))
            ?? bluetooth[0];
    }

    /// <summary>
    /// A newly connected Bluetooth speaker that is not the current selection. Used to offer
    /// "Switch to <name>?" without overriding a deliberate choice.
    /// </summary>
    public static AudioEndpoint? FindNewBluetooth(
        IReadOnlyList<AudioEndpoint> endpoints,
        string? selectedId,
        IReadOnlySet<string> knownIds)
    {
        foreach (var endpoint in endpoints)
        {
            if (!IsSelectable(endpoint) || !IsBluetoothOutput(endpoint)) continue;
            if (endpoint.Id.Equals(selectedId, StringComparison.OrdinalIgnoreCase)) continue;
            if (knownIds.Contains(endpoint.Id)) continue;
            return endpoint;
        }
        return null;
    }

    /// <summary>
    /// The two best outputs for a desktop with no built-in speakers: real names, right icons.
    /// Falls back to any two selectable outputs.
    /// </summary>
    public static (AudioEndpoint? First, AudioEndpoint? Second) ChooseTwoOutputs(
        IReadOnlyList<AudioEndpoint> endpoints,
        string? savedFirstId,
        string? savedSecondId)
    {
        var selectable = endpoints.Where(IsSelectable).ToArray();
        var first = Find(selectable, savedFirstId);
        if (string.IsNullOrWhiteSpace(savedFirstId))
        {
            var available = selectable.Where(x => !x.Id.Equals(savedSecondId, StringComparison.OrdinalIgnoreCase)).ToArray();
            first = Find(available, IsBuiltIn) ?? Find(available, x => !IsBluetoothOutput(x)) ?? Find(available, _ => true);
        }
        var remaining = selectable.Where(x => !x.Id.Equals(first?.Id, StringComparison.OrdinalIgnoreCase)).ToArray();
        var second = Find(remaining, savedSecondId);
        if (string.IsNullOrWhiteSpace(savedSecondId) || string.Equals(savedFirstId, savedSecondId, StringComparison.OrdinalIgnoreCase))
            second = Find(remaining, IsBluetoothOutput) ?? Find(remaining, _ => true);
        return (first, second);
    }

    /// <summary>Builds the candidate list used by pickers, with display names already cleaned.</summary>
    public static IReadOnlyList<DeviceCandidate> BuildCandidates(
        IReadOnlyList<AudioEndpoint> endpoints,
        IReadOnlyDictionary<string, DeviceFacts> facts,
        IReadOnlyDictionary<string, string>? customNames = null)
    {
        var result = new List<DeviceCandidate>();
        foreach (var endpoint in endpoints)
        {
            if (!IsSelectable(endpoint)) continue;
            facts.TryGetValue(endpoint.Id, out var endpointFacts);
            endpointFacts ??= new DeviceFacts();
            string? customName = null;
            customNames?.TryGetValue(endpoint.Id, out customName);
            var display = DeviceDisplayInfo.Describe(endpoint, endpointFacts, customName);
            result.Add(new DeviceCandidate(endpoint, endpointFacts, display.DisplayName, display.Kind));
        }
        return result;
    }

    private static AudioEndpoint? Find(IEnumerable<AudioEndpoint> endpoints, Func<AudioEndpoint, bool> predicate)
    {
        foreach (var endpoint in endpoints)
            if (predicate(endpoint)) return endpoint;
        return null;
    }

    private static AudioEndpoint? Find(IEnumerable<AudioEndpoint> endpoints, string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return Find(endpoints, x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }
}
