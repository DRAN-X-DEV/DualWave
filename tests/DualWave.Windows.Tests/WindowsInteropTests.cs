using DualWave.Windows.Interop;
using FluentAssertions;

namespace DualWave.Windows.Tests;

public class WindowsInteropTests
{
    [Fact]
    public void Policy_config_com_vtable_order_matches_windows_contract()
    {
        var methods = typeof(PolicyConfig.IPolicyConfig).GetMethods().Select(x => x.Name);
        methods.Should().Equal("GetMixFormat", "GetDeviceFormat", "ResetDeviceFormat", "SetDeviceFormat", "GetProcessingPeriod", "SetProcessingPeriod", "GetShareMode", "SetShareMode", "GetPropertyValue", "SetPropertyValue", "SetDefaultEndpoint", "SetEndpointVisibility");
    }
}
