# DualWave

**Two speakers. One experience.**

DualWave plays Windows audio through two compatible playback outputs. It operates offline, without accounts, advertisements or telemetry.

![DualWave beta.3 Home screen with two example outputs](docs/screenshots/home-dark-100.png)

The screenshot comes from the beta.3 app with sample devices.

## Release status

This repository contains the MIT-licensed source for the **0.9.0-beta.5**
candidate. The existing GitHub release is a source archive for developers.
Public installer and portable downloads are pending a Realtek + Croma listening
retest and clean offline Windows installation verification.

See [publication status](docs/PUBLICATION_STATUS.md),
[releases](https://github.com/DRAN-X-DEV/DualWave/releases), and
[report a bug](https://github.com/DRAN-X-DEV/DualWave/issues).
Do not download installers from unofficial mirrors.

## Install on Windows

**[View available GitHub releases](https://github.com/DRAN-X-DEV/DualWave/releases)** (currently source only). Do not mistake a source ZIP for the Windows installer.

For an existing local development checkout, the one-click `Build-Setup.cmd` entry point builds a local candidate and opens `dist/`, where the installer, portable ZIP and checksums are kept together. Double-click `dist/DualWave-Setup-x64.exe` after a successful build. End users need neither the SDK nor the build tools for a standalone installer. See [local workspace and cleanup](docs/LOCAL_WORKSPACE.md).

## Install and choose outputs

The release test target is **Windows 11 x64** with two compatible playback
endpoints. The local **DualWave-Setup-x64.exe** installer and
**DualWave-Portable-x64.zip** include the .NET 10 desktop runtime. A virtual
audio cable is optional for processing both outputs and microphone calibration.
The local installer is unsigned, so Windows may show a reputation warning.

DualWave opens directly to Home. Open **Settings** and use the primary and secondary output selectors. DualWave remembers both devices. Select a speaker card on Home to adjust its playback settings. Eligible devices include built-in and wired speakers, headphones, Bluetooth stereo, USB DACs, HDMI, DisplayPort, and other Windows playback endpoints. Driver and format support vary. See the [hardware evidence](docs/COMPATIBILITY.md).

## Playback and synchronization

DualWave chooses its capture backend automatically. With direct Windows playback, Windows plays the secondary output and DualWave mirrors its mix to the primary. Delay, balance and processing affect the mirrored copy. With an existing compatible virtual cable, DualWave renders both streams and can measure their acoustic timing with a microphone. The installer contains no audio drivers.

Use Balanced for neutral stereo. Each output card controls its Windows endpoint volume. Master volume controls the Windows default endpoint. To adjust timing by ear, disable automatic alignment on the rendered output and adjust its delay. With direct playback, swap the outputs if the other device needs delay.

If a device is missing, reconnect it in Windows and select **Re-check devices**. For Bluetooth, use the stereo endpoint. Check endpoint mute and ensure the source app follows the Windows default output. Review diagnostics before sharing them.

If you hear echo with direct playback, put the slower output in the secondary
slot and adjust the primary delay. Automatic alignment is an estimate. If
crackling or dropouts persist, copy diagnostics immediately after playback.

## Develop

Install the .NET SDK pinned in `global.json`. Run
`dotnet build DualWave.sln -c Release` and `./build/quality-check.ps1` from
the repository root. To build the local installer, install Inno Setup 6 and
run `Build-Setup.cmd` or `./build/local-release.ps1` using PowerShell 7.
For advanced packaging or CI, use `./build/package.ps1 -OutputDirectory artifacts/local-release` with a fresh output directory. Preview safe cache cleanup with `./build/clean-local.ps1`.

Core owns routing and stereo DSP. Windows owns endpoint enumeration, capture, rendering and recovery. App owns the WPF interface. See [contributing](CONTRIBUTING.md), [Windows verification](docs/VERIFY_ON_WINDOWS.md) and [upgrade compatibility](docs/REBRANDING.md).

See the [privacy policy](PRIVACY.md) for local storage and microphone calibration.

See [publishing updates](docs/PUBLISHING.md) for the maintainer release procedure.
