using DualWave.Core.Dsp;
using FluentAssertions;
using Xunit.Abstractions;

namespace DualWave.Core.Tests;

/// <summary>Checks the Lite profile: what it must do, what it must not do, and that it stays honest.</summary>
public class LitePresetTests
{
    private readonly ITestOutputHelper _output;
    public LitePresetTests(ITestOutputHelper output) => _output = output;

    [Fact]
    public void Lite_uses_a_one_hundred_eighty_hertz_laptop_high_pass()
    {
        PresetLibrary.Lite.LaptopHighPassHz.Should().Be(180);
        PresetLibrary.Get("Lite").LaptopHighPassHz.Should().Be(180);
    }

    [Fact]
    public void Lite_boosts_dialogue_and_widens_the_laptop_image()
    {
        PresetLibrary.Lite.FrontDialogueDb.Should().BeGreaterThan(0);
        PresetLibrary.Lite.FrontWidth.Should().BeGreaterThan(1);
    }

    [Fact]
    public void Lite_does_not_touch_the_bluetooth_feed()
    {
        // Lite mode never renders the Bluetooth feed, so the preset must not shape it.
        PresetLibrary.Lite.BtMidGainDb.Should().Be(0);
        PresetLibrary.Lite.SurroundGainDb.Should().Be(0);
        PresetLibrary.Lite.BassGainDb.Should().Be(0);
    }

    [Fact]
    public void Night_and_bass_are_hidden_in_lite_mode_but_the_rest_are_available()
    {
        PresetLibrary.IsAvailableInLiteMode("Lite").Should().BeTrue();
        PresetLibrary.IsAvailableInLiteMode("Standard").Should().BeTrue();
        PresetLibrary.IsAvailableInLiteMode("CinemaSurround").Should().BeTrue();
        PresetLibrary.IsAvailableInLiteMode("VoiceFocus").Should().BeTrue();
        PresetLibrary.IsAvailableInLiteMode("NightDialogue").Should().BeFalse();
        PresetLibrary.IsAvailableInLiteMode("BassTheatre").Should().BeFalse();
        PresetLibrary.IsAvailableInLiteMode(null).Should().BeFalse();
    }

    [Fact]
    public void Lite_is_the_fallback_when_the_saved_preset_cannot_run_in_lite_mode()
    {
        // The host must be able to move a Night/Bass user onto a preset Lite mode can render.
        PresetLibrary.IsAvailableInLiteMode("NightDialogue").Should().BeFalse();
        PresetLibrary.Get("Lite").Name.Should().Be("Lite");
    }
}
