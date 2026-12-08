<p align="center">
  <img src="assets/branding/dualwave-128.png" width="72" height="72" alt="">
</p>
<h1 align="center">DualWave</h1>
<p align="center"><strong>Open-source dual audio for Windows 11.</strong></p>
<p align="center">
  <a href="https://dran-x-dev.github.io/DualWave/"><strong>Official website</strong></a> ·
  <a href="#download-and-installation"><strong>Download beta.6</strong></a> ·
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

[Download the Windows installer (54.2 MiB)](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/DualWave-Setup-x64.exe) · [Download the portable ZIP (80.0 MiB)](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/DualWave-Portable-x64.zip)

Run the installer or extract the entire portable ZIP and open `DualWave.exe`. Both packages include the .NET Desktop Runtime. The installer is unsigned. If SmartScreen shows “Windows protected your PC,” verify the [installer’s SHA-256 checksum](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/SHA256SUMS.txt), then select **More info → Run anyway** if Windows offers it. [Release notes](https://github.com/DRAN-X-DEV/DualWave/releases/tag/v0.9.0-beta.6) · [All SHA-256 checksums](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/SHA256SUMS.txt) · [Source code](https://github.com/DRAN-X-DEV/DualWave/archive/refs/tags/v0.9.0-beta.6.zip)

### System requirements

- Windows 11 on a 64-bit Intel or AMD PC (x64).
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
