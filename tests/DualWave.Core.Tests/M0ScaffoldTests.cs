using DualWave.Core.Settings;
using FluentAssertions;

namespace DualWave.Core.Tests;

public class M0ScaffoldTests
{
    [Fact]
    public void Default_settings_have_version_two_and_two_outputs()
    {
        var settings = new AppSettings();
        settings.Version.Should().Be(2);
        settings.Outputs.Should().HaveCount(2);
        settings.Outputs.Select(x => x.Slot).Should().Equal("Laptop", "Bluetooth");
        settings.LoopbackFollowsEndpointVolume.Should().BeFalse();
    }
}
