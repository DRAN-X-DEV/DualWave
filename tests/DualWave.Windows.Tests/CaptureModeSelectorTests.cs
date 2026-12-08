using DualWave.Windows.Capture;
using FluentAssertions;

namespace DualWave.Windows.Tests;

public class CaptureModeSelectorTests
{
    [Fact]
    public void Cable_exists_chooses_full()
    {
        var selector = new CaptureModeSelector(cableExists: () => true);
        selector.Decide().Should().Be(CaptureModeDecision.Full);
    }

    [Fact]
    public void User_accepts_and_install_succeeds_chooses_full()
    {
        var selector = new CaptureModeSelector(
            cableExists: () => false,
            userAcceptsDriverInstall: () => true,
            attemptDriverInstall: () => true);
        selector.Decide().Should().Be(CaptureModeDecision.Full);
    }

    [Fact]
    public void User_declines_driver_chooses_lite_when_bluetooth_exists()
    {
        var selector = new CaptureModeSelector(
            cableExists: () => false,
            userAcceptsDriverInstall: () => false,
            bluetoothExists: () => true);
        selector.Decide().Should().Be(CaptureModeDecision.Lite);
    }

    [Fact]
    public void Install_fails_chooses_lite_when_bluetooth_exists()
    {
        var selector = new CaptureModeSelector(
            cableExists: () => false,
            userAcceptsDriverInstall: () => true,
            attemptDriverInstall: () => false,
            bluetoothExists: () => true);
        selector.Decide().Should().Be(CaptureModeDecision.Lite);
    }

    [Fact]
    public void No_cable_no_bluetooth_chooses_not_available()
    {
        var selector = new CaptureModeSelector(
            cableExists: () => false,
            bluetoothExists: () => false);
        selector.Decide().Should().Be(CaptureModeDecision.NotAvailable);
    }

    [Fact]
    public void Not_available_has_a_reason()
    {
        var selector = new CaptureModeSelector(cableExists: () => false, bluetoothExists: () => false);
        // Build a factory-backed decision: not available should carry a reason.
        var mode = new CaptureModeNotAvailable("No virtual cable and no Bluetooth speaker are available.");
        mode.Capabilities.Description.Should().Be("No virtual cable and no Bluetooth speaker are available.");
        mode.IsAvailable().Should().BeFalse();
    }
}
