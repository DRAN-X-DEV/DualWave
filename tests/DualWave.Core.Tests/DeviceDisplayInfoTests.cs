using DualWave.Core.Abstractions;
using DualWave.Core.Settings;
using FluentAssertions;

namespace DualWave.Core.Tests;

public class DeviceDisplayInfoTests
{
    private static AudioEndpoint Endpoint(string id, string name, EndpointKind kind, bool active = true) =>
        new(id, name, kind, new AudioFormat(48_000, 2), active);

    [Theory]
    [InlineData("Headphones (Croma 10W CRSP1520)", "Croma 10W CRSP1520")]
    [InlineData("Kopfhörer (Croma 10W CRSP1520)", "Croma 10W CRSP1520")]
    [InlineData("Haut-parleurs (Croma 10W CRSP1520)", "Croma 10W CRSP1520")]
    [InlineData("Auriculares (Croma 10W CRSP1520)", "Croma 10W CRSP1520")]
    [InlineData("Speakers (Croma 10W CRSP1520) Stereo", "Croma 10W CRSP1520")]
    [InlineData("Croma 10W CRSP1520 Hands-Free AG Audio", "Croma 10W CRSP1520")]
    [InlineData("Headset (Croma 10W CRSP1520 Hands-Free)", "Croma 10W CRSP1520")]
    public void Generic_windows_role_words_are_removed_in_any_supported_language(string windowsName, string expected)
    {
        DeviceDisplayInfo.CleanWindowsName(windowsName).Should().Be(expected);
    }

    [Fact]
    public void Laptop_and_desktop_built_in_names_do_not_depend_on_the_vendor_name()
    {
        var endpoint = Endpoint("built-in", "Lautsprecher (unbekannt)", EndpointKind.LaptopSpeaker);
        DeviceDisplayInfo.Describe(endpoint, new DeviceFacts(HasBattery: true)).DisplayName.Should().Be("This laptop");
        DeviceDisplayInfo.Describe(endpoint, new DeviceFacts(HasBattery: false)).DisplayName.Should().Be("Built-in speakers");
        DeviceDisplayInfo.Describe(endpoint, new DeviceFacts(HasBattery: true)).Kind.Should().Be(DeviceDisplayKind.BuiltInSpeakers);
    }

    [Fact]
    public void Bluetooth_class_and_form_factor_select_the_kind_not_english_words()
    {
        var speaker = Endpoint("bt1", "Dispositivo sconosciuto", EndpointKind.Bluetooth);
        DeviceDisplayInfo.Describe(speaker, new DeviceFacts(FormFactor: "Speakers")).Kind.Should().Be(DeviceDisplayKind.BluetoothSpeaker);
        DeviceDisplayInfo.Describe(speaker, new DeviceFacts(FormFactor: "Headphones")).Kind.Should().Be(DeviceDisplayKind.BluetoothHeadphones);
        DeviceDisplayInfo.Describe(speaker, new DeviceFacts(FormFactor: "Soundbar")).Kind.Should().Be(DeviceDisplayKind.Soundbar);
        var headphonesCod = (0x04u << 8) | (0x05u << 2);
        DeviceDisplayInfo.Describe(speaker, new DeviceFacts(BluetoothClassOfDevice: headphonesCod)).Kind.Should().Be(DeviceDisplayKind.BluetoothHeadphones);
    }

    [Fact]
    public void Two_bluetooth_devices_keep_distinct_names_and_ids()
    {
        var first = Endpoint("bt-a", "Headphones (Croma 10W CRSP1520)", EndpointKind.Bluetooth);
        var second = Endpoint("bt-b", "Headphones (Other BT700)", EndpointKind.Bluetooth);
        var a = DeviceDisplayInfo.Describe(first);
        var b = DeviceDisplayInfo.Describe(second);
        a.DisplayName.Should().Be("Croma 10W CRSP1520");
        b.DisplayName.Should().Be("Other BT700");
        a.Should().NotBe(b);
    }

    [Fact]
    public void Shared_diagnostic_endpoint_summary_omits_device_names_and_ids()
    {
        var endpoint = Endpoint("private-endpoint-id", "Private room speaker", EndpointKind.Bluetooth);

        var summary = DiagnosticsPrivacy.DescribeRenderEndpoint(0, endpoint);

        summary.Should().Contain("Output 1").And.Contain("Bluetooth").And.Contain("48000 Hz, 2 ch");
        summary.Should().NotContain(endpoint.Id).And.NotContain(endpoint.Name);
    }

    [Fact]
    public void Rename_by_endpoint_id_survives_windows_rename_and_remove_readd()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var store = new SettingsStore(path);
            var settings = new AppSettings();
            settings.DeviceNames["bt-stable-id"] = "Kitchen speaker";
            store.Save(settings);
            var loaded = store.Load();
            var before = Endpoint("bt-stable-id", "Headphones (Old Windows Name)", EndpointKind.Bluetooth, active: false);
            var after = Endpoint("bt-stable-id", "Kopfhörer (New Windows Name)", EndpointKind.Bluetooth);
            var renamedBefore = DeviceDisplayInfo.Describe(before, customName: loaded.DeviceNames[before.Id]);
            var renamedAfter = DeviceDisplayInfo.Describe(after, customName: loaded.DeviceNames[after.Id]);
            renamedBefore.DisplayName.Should().Be("Kitchen speaker");
            renamedAfter.DisplayName.Should().Be("Kitchen speaker");
            renamedBefore.Status.Should().Be("Not connected");
            renamedAfter.Status.Should().Be("Ready");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Custom_name_is_used_without_changing_the_hardware_classification()
    {
        var endpoint = Endpoint("bt", "Headphones (Croma 10W CRSP1520)", EndpointKind.Bluetooth);
        var display = DeviceDisplayInfo.Describe(endpoint, new DeviceFacts(FormFactor: "Headphones"), "Patio");
        display.DisplayName.Should().Be("Patio");
        display.FullName.Should().Be("Croma 10W CRSP1520");
        display.Kind.Should().Be(DeviceDisplayKind.BluetoothHeadphones);
        display.Subtitle.Should().Be("Bluetooth headphones");
    }
}
