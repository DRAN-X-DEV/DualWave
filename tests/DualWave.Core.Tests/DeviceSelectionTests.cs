using DualWave.Core.Abstractions;
using DualWave.Core.Settings;
using FluentAssertions;

namespace DualWave.Core.Tests;

/// <summary>
/// End-to-end checks of the live device service using fake endpoint lists. These cover the
/// situations that are hard to reproduce on one desk: translated Windows names, Hands-Free
/// entries, laptops and desktops, several Bluetooth speakers, renamed devices, and a device
/// that disappears and comes back.
/// </summary>
public class DeviceSelectionTests
{
    private static AudioEndpoint Endpoint(string id, string name, EndpointKind kind, bool active = true) =>
        new(id, name, kind, new AudioFormat(48_000, 2), active);

    private static AudioEndpoint Laptop(string name = "Speakers (Realtek(R) Audio)", bool active = true) =>
        Endpoint("laptop", name, EndpointKind.LaptopSpeaker, active);

    private static AudioEndpoint Bluetooth(string id, string name, bool active = true) =>
        Endpoint(id, name, EndpointKind.Bluetooth, active);

    private static AudioEndpoint Cable() =>
        Endpoint("cable", "CABLE Input (VB-Audio Virtual Cable)", EndpointKind.VirtualCable);

    // ---------- First-run automatic selection ----------

    [Fact]
    public void First_run_picks_the_built_in_speaker_and_the_current_default_bluetooth_device()
    {
        var endpoints = new[]
        {
            Laptop(),
            Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)"),
            Bluetooth("bt-b", "Headphones (Kitchen BT700)"),
            Cable()
        };

        var laptop = DeviceSelection.ChooseBuiltIn(endpoints, savedId: null);
        var bluetooth = DeviceSelection.ChooseBluetooth(endpoints, savedId: null, windowsDefaultId: "bt-b");

        laptop.Should().NotBeNull();
        laptop!.Value.Id.Should().Be("laptop");
        bluetooth.Should().NotBeNull();
        bluetooth!.Value.Id.Should().Be("bt-b");
    }

    [Fact]
    public void A_saved_choice_is_never_overridden_by_another_device()
    {
        var endpoints = new[]
        {
            Laptop(),
            Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)"),
            Bluetooth("bt-b", "Headphones (Kitchen BT700)")
        };

        var bluetooth = DeviceSelection.ChooseBluetooth(endpoints, savedId: "bt-a", windowsDefaultId: "bt-b");
        bluetooth!.Value.Id.Should().Be("bt-a");
    }

    [Fact]
    public void An_empty_bluetooth_slot_fills_itself_on_the_next_poll()
    {
        var endpoints = new[] { Laptop(), Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)") };
        DeviceSelection.ChooseBluetooth(endpoints, savedId: "", windowsDefaultId: null)
            .Should().NotBeNull();
    }

    [Fact]
    public void Hands_free_and_headset_entries_are_never_offered_as_speakers()
    {
        var endpoints = new[]
        {
            Laptop(),
            Bluetooth("bt-hfp", "Headset (Croma 10W CRSP1520 Hands-Free)"),
            Bluetooth("bt-stereo", "Headphones (Croma 10W CRSP1520)")
        };

        var bluetooth = DeviceSelection.ChooseBluetooth(endpoints, savedId: null, windowsDefaultId: "bt-hfp");
        bluetooth!.Value.Id.Should().Be("bt-stereo");
        DeviceSelection.IsBluetoothOutput(endpoints[1]).Should().BeFalse();
    }

    [Fact]
    public void The_virtual_cable_is_never_selected_as_a_speaker()
    {
        var endpoints = new[] { Cable(), Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)") };
        DeviceSelection.IsSelectable(endpoints[0]).Should().BeFalse();
        DeviceSelection.ChooseBuiltIn(endpoints, savedId: null)!.Value.Id.Should().Be("bt-a");
    }

    // ---------- Two Bluetooth speakers ----------

    [Fact]
    public void Two_bluetooth_speakers_keep_distinct_clean_names()
    {
        var endpoints = new[]
        {
            Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)"),
            Bluetooth("bt-b", "Kopfhörer (Küche BT700)")
        };

        var first = DeviceDisplayInfo.Describe(endpoints[0]);
        var second = DeviceDisplayInfo.Describe(endpoints[1]);

        first.DisplayName.Should().Be("Croma 10W CRSP1520");
        second.DisplayName.Should().Be("Küche BT700");
        first.DisplayName.Should().NotBe(second.DisplayName);
    }

    [Fact]
    public void A_new_speaker_is_offered_once_without_overriding_the_current_one()
    {
        var known = new HashSet<string>(["bt-a"], StringComparer.OrdinalIgnoreCase);
        var endpoints = new[]
        {
            Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)"),
            Bluetooth("bt-b", "Headphones (Kitchen BT700)")
        };

        var added = DeviceSelection.FindNewBluetooth(endpoints, selectedId: "bt-a", known);
        added.Should().NotBeNull();
        added!.Value.Id.Should().Be("bt-b");

        // Once it is known, it is not offered again.
        known.Add("bt-b");
        DeviceSelection.FindNewBluetooth(endpoints, selectedId: "bt-a", known).Should().BeNull();
    }

    [Fact]
    public void The_selected_speaker_is_never_offered_as_a_new_one()
    {
        var endpoints = new[] { Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)") };
        DeviceSelection.FindNewBluetooth(endpoints, selectedId: "bt-a", knownIds: new HashSet<string>())
            .Should().BeNull();
    }

    // ---------- Translated Windows names ----------

    [Theory]
    [InlineData("Lautsprecher (Realtek(R) Audio)", "Realtek(R) Audio")]
    [InlineData("Altavoces (Croma 10W CRSP1520)", "Croma 10W CRSP1520")]
    [InlineData("Auriculares (Kitchen BT700)", "Kitchen BT700")]
    [InlineData("Altoparlanti (Croma 10W CRSP1520)", "Croma 10W CRSP1520")]
    [InlineData("Cuffie (Kitchen BT700)", "Kitchen BT700")]
    [InlineData("Hoofdtelefoon (Croma 10W CRSP1520)", "Croma 10W CRSP1520")]
    [InlineData("Luidsprekers (Kitchen BT700)", "Kitchen BT700")]
    public void Translated_windows_names_are_cleaned_the_same_way(string windowsName, string expected)
    {
        DeviceDisplayInfo.CleanWindowsName(windowsName).Should().Be(expected);
    }

    [Fact]
    public void A_name_that_is_only_generic_words_keeps_the_original_text()
    {
        DeviceDisplayInfo.CleanWindowsName("Speakers").Should().Be("Speakers");
        DeviceDisplayInfo.CleanWindowsName("Kopfhörer").Should().Be("Kopfhörer");
    }

    // ---------- Laptop and desktop ----------

    [Fact]
    public void A_laptop_with_a_battery_is_called_this_laptop()
    {
        var endpoint = Laptop("Speakers (Realtek(R) Audio)");
        var display = DeviceDisplayInfo.Describe(endpoint, new DeviceFacts(HasBattery: true));
        display.DisplayName.Should().Be("This laptop");
        display.Kind.Should().Be(DeviceDisplayKind.BuiltInSpeakers);
        display.Icon.Should().NotBeEmpty();
    }

    [Fact]
    public void A_desktop_without_a_battery_is_called_built_in_speakers()
    {
        var endpoint = Laptop("Speakers (Realtek(R) Audio)");
        var display = DeviceDisplayInfo.Describe(endpoint, new DeviceFacts(HasBattery: false));
        display.DisplayName.Should().Be("Built-in speakers");
    }

    [Fact]
    public void A_desktop_with_no_built_in_speaker_uses_two_real_outputs()
    {
        var endpoints = new[]
        {
            Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)"),
            Endpoint("usb", "USB Audio Device (Focusrite Scarlett)", EndpointKind.Other)
        };

        var (first, second) = DeviceSelection.ChooseTwoOutputs(endpoints, savedFirstId: null, savedSecondId: null);
        first.Should().NotBeNull();
        second.Should().NotBeNull();
        first!.Value.Id.Should().NotBe(second!.Value.Id);

        // The USB device fills the laptop slot because there is no built-in speaker.
        first!.Value.Id.Should().Be("usb");
        var display = DeviceDisplayInfo.Describe(first!.Value, new DeviceFacts(EnumeratorName: "USB"));
        display.DisplayName.Should().Be("Focusrite Scarlett");
        display.Kind.Should().Be(DeviceDisplayKind.UsbSpeaker);

        // The Bluetooth speaker fills the second slot.
        second!.Value.Id.Should().Be("bt-a");
        var bt = DeviceDisplayInfo.Describe(second!.Value);
        bt.DisplayName.Should().Be("Croma 10W CRSP1520");
        bt.Kind.Should().Be(DeviceDisplayKind.BluetoothSpeaker);
    }

    [Fact]
    public void User_order_and_disconnected_slots_are_preserved()
    {
        var usb = new AudioEndpoint("usb", "External DAC", EndpointKind.Other, new AudioFormat(44100, 2), true);
        var bt = Bluetooth("bt", "Stereo headphones");
        var pair = DeviceSelection.ChooseTwoOutputs([usb, bt], bt.Id, usb.Id);
        pair.First.Should().Be(bt);
        pair.Second.Should().Be(usb);
        DeviceSelection.ChooseTwoOutputs([usb], "offline", usb.Id).First.Should().BeNull();
        DeviceSelection.ChooseTwoOutputs([usb], usb.Id, usb.Id).Second.Should().BeNull();
    }

    // ---------- Rename ----------

    [Fact]
    public void A_custom_name_survives_a_windows_rename_and_a_reconnect()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var store = new SettingsStore(path);
            var settings = new AppSettings();
            settings.DeviceNames["bt-stable"] = "Kitchen speaker";
            store.Save(settings);
            var loaded = store.Load();

            var before = Bluetooth("bt-stable", "Headphones (Old Name)", active: false);
            var after = Bluetooth("bt-stable", "Kopfhörer (New Name)");

            DeviceDisplayInfo.Describe(before, customName: loaded.DeviceNames[before.Id]).DisplayName
                .Should().Be("Kitchen speaker");
            DeviceDisplayInfo.Describe(after, customName: loaded.DeviceNames[after.Id]).DisplayName
                .Should().Be("Kitchen speaker");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Removing_and_re_adding_a_speaker_keeps_the_custom_name()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var store = new SettingsStore(path);
            var settings = new AppSettings();
            settings.DeviceNames["bt-stable"] = "Patio";
            store.Save(settings);

            // The device disappears.
            var gone = Bluetooth("bt-stable", "Headphones (Old Name)", active: false);
            var goneDisplay = DeviceDisplayInfo.Describe(gone, customName: "Patio");
            goneDisplay.Status.Should().Be("Not connected");
            goneDisplay.DisplayName.Should().Be("Patio");

            // It comes back with a new Windows name and the same endpoint ID.
            var back = Bluetooth("bt-stable", "Kopfhörer (New Name)");
            var backDisplay = DeviceDisplayInfo.Describe(back, customName: "Patio");
            backDisplay.DisplayName.Should().Be("Patio");
            backDisplay.FullName.Should().Be("New Name");
            backDisplay.Status.Should().Be("Ready");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void The_bluetooth_candidates_list_uses_the_cleaned_names()
    {
        var endpoints = new[]
        {
            Laptop(),
            Bluetooth("bt-a", "Headphones (Croma 10W CRSP1520)"),
            Bluetooth("bt-b", "Kopfhörer (Küche BT700)")
        };
        var candidates = DeviceSelection.BuildCandidates(endpoints, new Dictionary<string, DeviceFacts>());
        candidates.Should().HaveCount(3);
        candidates[1].DisplayName.Should().Be("Croma 10W CRSP1520");
        candidates[2].DisplayName.Should().Be("Küche BT700");
        candidates[1].Kind.Should().Be(DeviceDisplayKind.BluetoothSpeaker);
    }
}
