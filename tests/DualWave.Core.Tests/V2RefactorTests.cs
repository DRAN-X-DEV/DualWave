using DualWave.Core.Abstractions;
using DualWave.Core.Engine;
using DualWave.Core.Settings;
using FluentAssertions;

namespace DualWave.Core.Tests;

public class V2RefactorTests
{
    [Fact]
    public void Bluetooth_stereo_is_offered_and_hands_free_is_never_offered()
    {
        var tg113 = new EndpointDescriptor("tg113", "Headphones (TG113)", @"BTHENUM\DEV_41427A9C62A5", "BTHENUM", 48000, 2);
        var tg113Hfp = new EndpointDescriptor("tg113-hfp", "Headset (TG113 Hands-Free AG Audio)", @"BTHHFENUM\DEV_41427A9C62A5", "BTHHFENUM", 16000, 1);
        var croma = new EndpointDescriptor("croma", "Speakers (Croma)", @"BTHENUM\DEV_D67014B79ACE", "BTHENUM", 48000, 2);
        var cromaHfp = new EndpointDescriptor("croma-hfp", "Headset (Croma Hands-Free AG Audio)", @"BTHHFENUM\DEV_D67014B79ACE", "BTHHFENUM", 16000, 1);

        EndpointClassifier.Classify(tg113).Kind.Should().Be(EndpointKind.Bluetooth);
        EndpointClassifier.Classify(tg113).IsOffered.Should().BeTrue();
        EndpointClassifier.Classify(croma).Kind.Should().Be(EndpointKind.Bluetooth);
        EndpointClassifier.Classify(croma).IsOffered.Should().BeTrue();
        EndpointClassifier.Classify(tg113Hfp).IsOffered.Should().BeFalse();
        EndpointClassifier.Classify(cromaHfp).IsOffered.Should().BeFalse();
        EndpointClassifier.IsHandsFree(tg113Hfp).Should().BeTrue();
        EndpointClassifier.IsHandsFree(cromaHfp).Should().BeTrue();
    }

    [Fact]
    public void Laptop_cable_display_and_intel_offload_are_classified_by_the_v2_rules()
    {
        var realtek = new EndpointDescriptor("realtek", "Speakers (Realtek(R) Audio)", @"HDAUDIO\FUNC_01", "HDAUDIO", 48000, 2, FormFactor: "Speakers");
        var usbDefault = new EndpointDescriptor("usb", "Speakers (USB Audio)", @"USB\VID_1234", "USB", 48000, 2, true);
        var hdmi = new EndpointDescriptor("hdmi", "NVIDIA High Definition Audio (HDMI)", @"HDAUDIO\FUNC_01", "HDAUDIO", 48000, 2, true);
        var cable = new EndpointDescriptor("cable", "CABLE Input (VB-Audio Virtual Cable)", @"SWD\MMDEVAPI\CABLE", "SWD", 48000, 2);
        var intelOffload = new EndpointDescriptor("intel", "Headphones (TG113)", @"INTELAUDIO\FUNC_01", "INTELAUDIO", 48000, 2);

        EndpointClassifier.Classify(realtek).Kind.Should().Be(EndpointKind.LaptopSpeaker);
        EndpointClassifier.Classify(realtek).IsOffered.Should().BeTrue();
        EndpointClassifier.Classify(usbDefault).Kind.Should().Be(EndpointKind.Other);
        EndpointClassifier.Classify(hdmi).Kind.Should().Be(EndpointKind.Other);
        EndpointClassifier.Classify(hdmi).IsOffered.Should().BeTrue();
        EndpointClassifier.Classify(cable).Kind.Should().Be(EndpointKind.VirtualCable);
        EndpointClassifier.Classify(cable).IsOffered.Should().BeFalse();
        EndpointClassifier.Classify(intelOffload, bluetoothNameMatch: true).Kind.Should().Be(EndpointKind.Bluetooth);
        EndpointClassifier.Classify(intelOffload, bluetoothNameMatch: true).IsOffered.Should().BeTrue();
    }

    [Fact]
    public void Version_one_settings_are_migrated_to_two_outputs()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "settings.json");
        var store = new SettingsStore(path);
        const string json = """
        {
          "version": 1,
          "captureEndpointId": "cable-id",
          "keepCableAsDefault": true,
          "outputs": [
            { "slot": "Front", "endpointId": "laptop-id", "role": "CenterDialogue", "volumePct": 100, "mute": false,
              "autoAlign": true, "delayMs": 150, "trimMs": 2, "measuredLatencyMs": null, "deviceType": "LaptopSpeaker", "enabled": true },
            { "slot": "Speaker2", "endpointId": "croma-id", "role": "LeftSurround", "volumePct": 80, "mute": false,
              "autoAlign": true, "delayMs": 0, "trimMs": 0, "measuredLatencyMs": null, "deviceType": "Bluetooth", "enabled": true },
            { "slot": "Speaker3", "endpointId": "tg113-id", "role": "RightSurround", "volumePct": 70, "mute": false,
              "autoAlign": true, "delayMs": 0, "trimMs": 0, "measuredLatencyMs": null, "deviceType": "Bluetooth", "enabled": true }
          ],
          "masterVolumePct": 65,
          "loopbackFollowsEndpointVolume": null
        }
        """;
        try
        {
            File.WriteAllText(path, json);
            var settings = store.Load();

            settings.Version.Should().Be(2);
            settings.Outputs.Should().HaveCount(2);
            settings.Outputs[0].Slot.Should().Be("Laptop");
            settings.Outputs[0].Role.Should().Be("Front");
            settings.Outputs[0].EndpointId.Should().Be("laptop-id");
            settings.Outputs[0].DelayMs.Should().Be(150);
            settings.Outputs[0].TrimMs.Should().Be(2);
            settings.Outputs[1].Slot.Should().Be("Bluetooth");
            settings.Outputs[1].Role.Should().Be("SurroundBass");
            settings.Outputs[1].EndpointId.Should().Be("croma-id");
            settings.Outputs[1].VolumePct.Should().Be(80);
            settings.Outputs.Should().NotContain(x => x.Slot == "Speaker3");
            settings.LoopbackFollowsEndpointVolume.Should().BeFalse();
            settings.MasterVolumePct.Should().Be(65);
            settings.CaptureEndpointId.Should().Be("cable-id");
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void Version_two_settings_round_trip_the_strategy_and_window()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "settings.json");
        var store = new SettingsStore(path);
        try
        {
            var settings = new AppSettings { MasterVolumePct = 55 };
            settings.Outputs[1] = settings.Outputs[1] with { EndpointId = "croma-id", Strategy = 3 };
            settings.Window = new WindowSettings { X = 12, Y = 34, W = 800, H = 620 };
            store.Save(settings);

            var loaded = store.Load();
            loaded.Version.Should().Be(2);
            loaded.Outputs[1].EndpointId.Should().Be("croma-id");
            loaded.Outputs[1].Strategy.Should().Be(3);
            loaded.Window.X.Should().Be(12);
            loaded.Window.W.Should().Be(800);
        }
        finally { foreach (var file in Directory.GetFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path) + "*")) File.Delete(file); }
    }

    [Fact]
    public void Bluetooth_everything_is_a_mono_mix_and_laptop_keeps_stereo()
    {
        const int rate = 48000;
        var engine = new AudioEngine(rate, rate);
        engine.Publish(new EngineParams(
            Laptop: new OutputParams(Role: OutputRoles.Everything),
            Bluetooth: new OutputParams(Role: OutputRoles.Everything)));
        var input = new float[rate * 2];
        for (var frame = 0; frame < rate; frame++) input[frame * 2] = (float)(.5 * Math.Sin(2 * Math.PI * 1000 * frame / rate));
        engine.Process(input);
        double laptopLeft = 0, laptopRight = 0;
        for (var i = rate * 2 / 4; i < input.Length; i += 2)
        {
            laptopLeft += engine.Outputs[0][i] * engine.Outputs[0][i];
            laptopRight += engine.Outputs[0][i + 1] * engine.Outputs[0][i + 1];
            engine.Outputs[1][i].Should().BeApproximately(engine.Outputs[1][i + 1], 1e-6f);
        }
        laptopLeft.Should().BeGreaterThan(laptopRight * 1000);
    }
}
