<p align="center"><img src="assets/branding/dualwave-256.png" alt="DualWave logo" width="96"></p>
<h1 align="center">DualWave</h1>
<p align="center"><strong>Two speakers. One experience.</strong></p>
<p align="center">Play your Windows audio through two compatible outputs with one desktop app.</p>
<p align="center">
  <a href="https://github.com/DRAN-X-DEV/DualWave/actions/workflows/build.yml"><img src="https://github.com/DRAN-X-DEV/DualWave/actions/workflows/build.yml/badge.svg?branch=main" alt="Build status"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue" alt="MIT license"></a>
</p>
<p align="center"><a href="docs/README.md">Documentation</a> · <a href="https://github.com/DRAN-X-DEV/DualWave/issues/new/choose">Report an issue</a></p>

## Download and installation

The current public release is a **source preview**. The standalone Windows installer and portable ZIP will be available after the offline installation and playback checks pass. [GitHub Releases](https://github.com/DRAN-X-DEV/DualWave/releases) · [Release status](docs/release/PUBLICATION_STATUS.md)

The standalone packages include the .NET Desktop Runtime. If you already have a local test package, run the installer or extract the entire portable ZIP and open `DualWave.exe`.

## Screenshots

<p align="center"><img src="docs/screenshots/home-dark-100.png" alt="DualWave Home showing two sample outputs and the Windows volume control" width="760"></p>

Captured from DualWave using its sample audio devices.

## Features

- Play through two compatible Windows audio outputs.
- Choose each output in Settings and adjust its volume independently.
- Use estimated alignment or adjust the mirrored output delay manually.
- Use Windows playback directly. An optional virtual cable enables processing and microphone calibration for both outputs.

## System requirements

The current release test target is **Windows 11 x64** with two compatible playback endpoints. Device and format support varies. [Compatibility evidence](docs/user-guide/COMPATIBILITY.md)

## Quick start

1. Connect or pair both outputs in Windows.
2. Open DualWave and select the two outputs in **Settings**. For a laptop and a Bluetooth speaker, start with the laptop as primary.
3. Play audio and adjust volume from Home. If an output is missing, choose **Re-check devices** in Settings.

[Setup and troubleshooting](docs/user-guide/GETTING_STARTED.md)

## Privacy and security

DualWave works offline and has no accounts, ads, or telemetry. [Privacy policy](PRIVACY.md) · [Report a vulnerability](SECURITY.md)

## Developer documentation

Use the .NET SDK pinned in `global.json`. On Windows, run `dotnet build DualWave.sln -c Release` and `./build/quality-check.ps1`. With PowerShell 7 and Inno Setup installed, `Build-Setup.cmd` builds a local candidate.

[Documentation index](docs/README.md) · [Workspace and packaging](docs/development/LOCAL_WORKSPACE.md)

## Contributing and licensing

DualWave is available under the [MIT license](LICENSE). See the [contribution guide](CONTRIBUTING.md), [code of conduct](CODE_OF_CONDUCT.md), and [third-party notices](THIRD_PARTY_NOTICES.md).
