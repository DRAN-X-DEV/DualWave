<p align="center">
  <img src="assets/branding/dualwave-128.png" width="72" height="72" alt="">
</p>
<h1 align="center">DualWave</h1>
<p align="center"><strong>Open-source dual audio for Windows 11.</strong></p>
<p align="center">
  <a href="https://dran-x-dev.github.io/DualWave/"><strong>Official website</strong></a> ·
  <a href="#download-and-installation"><strong>Download 0.9.0-beta.6</strong></a> ·
  <a href="#quick-start">Quick start</a>
</p>
<p align="center">
  <a href="https://github.com/DRAN-X-DEV/DualWave/actions/workflows/build.yml"><img src="https://github.com/DRAN-X-DEV/DualWave/actions/workflows/build.yml/badge.svg?branch=main" alt="Build status"></a>
</p>

DualWave plays Windows audio through your laptop speakers and a Bluetooth speaker at the same time, or through another pair of compatible playback devices. Adjust each output’s volume and tune the mirrored playback delay to reduce audible echo. The app works offline.

<p align="center">
  <img src="docs/screenshots/outputs-ready.png" width="760" alt="DualWave Home showing both outputs ready, with the laptop and a second Bluetooth speaker connected.">
</p>

## Download and installation

**[DualWave v0.9.0-beta.6](https://github.com/DRAN-X-DEV/DualWave/releases/tag/v0.9.0-beta.6) is available for Windows 11 x64.**

[Download the x64 Windows installer (54.2 MiB)](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/DualWave-Setup-x64.exe) · [Download the x64 portable ZIP (80.0 MiB)](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/DualWave-Portable-x64.zip)

Run the installer or extract the entire portable ZIP and open `DualWave.exe`. Both packages include the .NET Desktop Runtime. [Release notes](https://github.com/DRAN-X-DEV/DualWave/releases/tag/v0.9.0-beta.6) · [SHA-256 checksums](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/SHA256SUMS.txt) · [Source ZIP](https://github.com/DRAN-X-DEV/DualWave/archive/refs/tags/v0.9.0-beta.6.zip)

If SmartScreen warns about the unsigned installer, confirm the file came from the official release and compare its SHA-256 with the [published value](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/SHA256SUMS.txt). If it matches and your PC’s policy permits it, you can choose **More info → Run anyway** when Windows offers that option. From the download folder, run the following command.

```powershell
Get-FileHash -Algorithm SHA256 .\DualWave-Setup-x64.exe
```

### System requirements

- **Windows 11 x64** on a 64-bit Intel or AMD PC is the verified platform for this beta.
- Windows 10 22H2 x64 is a legacy target with deployment unverified. See [Windows lifecycle information](https://learn.microsoft.com/en-us/lifecycle/faq/windows) and [Microsoft’s .NET support matrix](https://learn.microsoft.com/en-us/dotnet/core/install/windows).
- Windows 11 ARM64 (including Snapdragon PCs) is experimental and untested on physical hardware. This beta has no native ARM64 package.
- Two compatible playback devices recognized by Windows. Use the **Stereo** profile (A2DP) for Bluetooth playback.
- A microphone is optional for playback and required for acoustic calibration with a compatible virtual audio cable.

## Quick start

1. Connect both devices in Windows. Pair and connect any Bluetooth speaker before opening DualWave.
2. Open **Settings → Speakers** and set the **Primary output** and **Secondary output**. For a laptop and Bluetooth speaker, start with the laptop as primary and the Bluetooth speaker as secondary.
3. Start playback in an app that uses the Windows default output. Open either speaker card on Home to adjust that device's volume or mute it.
4. If you hear an echo in direct playback mode, open the primary speaker card, turn off automatic sync, and adjust its delay by ear.

If an output is missing, reconnect it in Windows and select **Re-check devices** in DualWave Settings. See the [user guide](docs/user-guide/GETTING_STARTED.md) or [screenshots and the delay walkthrough](https://dran-x-dev.github.io/DualWave/#screenshots).

## Features

- **Use the devices you already have.** Select two Windows playback outputs, such as built-in speakers, wired headphones, a Bluetooth stereo speaker, a USB audio device, or an HDMI or DisplayPort display with audio. Compatibility depends on the device and driver.
- **Control each output separately.** Set volume and mute from the speaker cards. DualWave remembers the selected Windows devices between sessions.
- **Adjust sound on outputs DualWave renders.** Start with **Balanced** for neutral stereo, choose a preset such as **Movie** or **Voice**, or adjust stereo balance and speaker EQ.
- **Keep playback controls in the tray.** Keep DualWave running when you close the window and open its volume and preset controls from the system tray.

## Audio routing and limitations

DualWave selects a routing mode based on the available playback and capture devices.

- **Direct playback (Lite).** Windows plays the secondary output directly and DualWave mirrors that audio to the primary output. Both devices have volume and mute controls. Delay, EQ, balance, and effects apply to the primary output. If you need to delay the other device, switch the primary and secondary selections.
- **Virtual cable (Full).** With an independently installed compatible virtual audio cable, DualWave renders and can process both outputs. A microphone can measure the acoustic timing difference during calibration. DualWave ships without audio drivers.

Bluetooth adds transport latency. Direct playback uses a timing estimate, so the best delay setting can vary by device and material. Bluetooth Hands-Free playback and Dolby or DTS decoding are unsupported. Movie mode uses stereo processing to simulate surround. See the [hardware compatibility notes](docs/user-guide/COMPATIBILITY.md).

## How DualWave compares

DualWave focuses on playing the same Windows mix through two outputs with separate volume controls and adjustable delay. It runs offline, is MIT-licensed, and bundles no audio drivers.

- [Voicemeeter](https://vb-audio.com/Voicemeeter/). Virtual mixer with audio inputs, outputs, and virtual devices for mixing and routing multiple sources.
- [Audio Router](https://github.com/audiorouterdev/audio-router). Routes individual programs to different playback devices and can duplicate a program’s audio stream.
- [Equalizer APO](https://sourceforge.net/projects/equalizerapo/). System-wide equalization and filtering through the Windows Audio Processing Object framework.

See the [website FAQ](https://dran-x-dev.github.io/DualWave/#faq) for compatibility, echo, and installer questions.

## Privacy

DualWave processes playback on your PC and works offline. It has no accounts, telemetry, audio uploads, or automatic updater. Optional microphone calibration analyzes samples in memory and stores calibration results locally. Review diagnostic reports before sharing them. See the [privacy policy](docs/security/PRIVACY.md) for local data and log details.

## Build from source

On Windows x64, install the .NET SDK pinned in [`global.json`](global.json). Run these commands in PowerShell.

```powershell
git clone https://github.com/DRAN-X-DEV/DualWave.git
cd DualWave
dotnet build DualWave.sln -c Release
dotnet run --project src/DualWave.App -c Release --no-build
```

Run `dotnet test DualWave.sln -c Release` for the test suite. To build the installer locally, follow the [packaging instructions](docs/development/LOCAL_WORKSPACE.md#build-a-new-local-candidate).

## Documentation

- [Project website](https://dran-x-dev.github.io/DualWave/) and [documentation index](docs/README.md)
- [Audio architecture and design decisions](docs/architecture/DECISIONS.md)
- [Windows verification and hardware test procedure](docs/release/VERIFY_ON_WINDOWS.md)
- [Local development workflow](docs/development/LOCAL_WORKSPACE.md)

## Contributing

Report bugs or request features through [GitHub Issues](https://github.com/DRAN-X-DEV/DualWave/issues/new/choose). For audio issues, include your Windows version, both output devices, and steps to reproduce. See the [contribution guide](.github/CONTRIBUTING.md) for pull requests and the [security policy](.github/SECURITY.md) for private vulnerability reporting.

## License

DualWave is released under the [MIT License](LICENSE). See the [third-party notices](docs/security/THIRD_PARTY_NOTICES.md) for dependency licenses.
