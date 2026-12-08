<p align="center"><img src="assets/branding/dualwave-256.png" alt="DualWave logo" width="80"></p>
<h1 align="center">DualWave</h1>
<p align="center"><strong>Two speakers. One experience.</strong></p>
<p align="center">
  <a href="#system-requirements"><img src="https://img.shields.io/badge/Windows%2011-x64-343a40?style=flat-square" alt="Windows 11 x64 target"></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/Open%20source-MIT-343a40?style=flat-square" alt="Open source under MIT"></a>
  <a href="PRIVACY.md"><img src="https://img.shields.io/badge/Offline-343a40?style=flat-square" alt="Works offline"></a>
</p>
<p align="center">
  <a href="docs/release/PUBLICATION_STATUS.md"><img src="https://img.shields.io/badge/Windows%20release%20status-238636?style=for-the-badge" alt="Check Windows release status"></a>
</p>
<p align="center"><sub>Public source preview available · Windows installer pending verification</sub></p>

---

<h2 align="center">Powerful audio. Simple controls.</h2>

Play Windows audio through two compatible outputs with independent volume controls and timing adjustment.

<table align="center">
  <tr>
    <td align="center"><strong>Dual output</strong><br>Play through two compatible devices.</td>
    <td align="center"><strong>Audio synchronization</strong><br>Estimate alignment or adjust delay manually.</td>
  </tr>
  <tr>
    <td align="center"><strong>Volume control</strong><br>Adjust each output independently.</td>
    <td align="center"><strong>Privacy first</strong><br>Works offline, with no accounts or telemetry.</td>
  </tr>
</table>

## Screenshots

<p align="center"><img src="docs/screenshots/home-dark-100.png" alt="DualWave Home showing two sample outputs and the Windows volume control" width="760"></p>

Captured from DualWave using its sample audio devices.

## Download and installation

The [public release](https://github.com/DRAN-X-DEV/DualWave/releases) contains source code. Windows packages are pending [offline installation and playback checks](docs/release/PUBLICATION_STATUS.md).

Local standalone packages include the .NET Desktop Runtime. Run the installer or extract the entire portable ZIP and open `DualWave.exe`. Direct playback uses Windows audio. An optional virtual cable enables processing and microphone calibration for both outputs.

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
