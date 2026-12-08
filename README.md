# DualWave

**Two speakers. One experience.**

DualWave plays Windows audio through two compatible playback outputs. It operates offline, without accounts, advertisements or telemetry.

## Release status

This is the official **source preview**, licensed under MIT. No installer or portable
download is approved for public distribution yet. The local 0.9.0-beta candidate
uses an unsupported .NET 8 runtime, and the Windows SDK projection redistribution
terms require confirmation. This is not a stable 1.0.0 release.

See [publication status](docs/PUBLICATION_STATUS.md),
[releases](https://github.com/DRAN-X-DEV/DualWave/releases), and
[report a bug](https://github.com/DRAN-X-DEV/DualWave/issues).
Do not download installers from unofficial mirrors.

## Install and choose outputs

The current source targets Windows x64, build 19041 or newer. The following describes
local development builds, not an available public installer. Local packages are
named **DualWave-Setup.exe** and **DualWave-portable.zip**; they include the runtime
and are unsigned. Binary distribution is withheld pending the checks above.

On Home, open **Choose outputs** to pick the primary and secondary devices or swap them. DualWave remembers each Windows endpoint ID. Use **Sound check** to confirm you can hear each output. Eligible devices include built-in and wired speakers, headphones, Bluetooth stereo, USB DACs, HDMI, DisplayPort, and other Windows playback endpoints. Driver and format support vary. See the [hardware evidence](docs/COMPATIBILITY.md).

## Playback and synchronization

DualWave chooses its capture backend automatically. With direct Windows playback, Windows plays the secondary output and DualWave mirrors its mix to the primary. Delay, balance and processing affect the mirrored copy. With an existing compatible virtual cable, DualWave renders both streams and can measure their acoustic timing with a microphone. The installer contains no audio drivers.

Use Balanced for neutral stereo. Each output card controls its Windows endpoint volume. Master volume controls the Windows default endpoint. To adjust timing by ear, disable automatic alignment on the rendered output and adjust its delay. With direct playback, swap the outputs if the other device needs delay.

If a device is missing, reconnect it in Windows and select **Re-check devices**. For Bluetooth, use the stereo endpoint. Check endpoint mute and ensure the source app follows the Windows default output. Review diagnostics before sharing them.

## Develop

Install the .NET 8 SDK and Inno Setup 6. Run `dotnet build DualWave.sln -c Release`, `./build/quality-check.ps1`, and `./build/package.ps1 -OutputDirectory artifacts/local-release` from the repository root. Choose a fresh package directory.

.NET 8 is retained here to reproduce the current source. It is out of support;
qualifying a supported runtime is required before distributing application packages.
Inno Setup is needed only for local installer compilation, not for building or testing
the source. Review third-party terms before redistributing locally built binaries.

Core owns routing and stereo DSP. Windows owns endpoint enumeration, capture, rendering and recovery. App owns the WPF interface. See [contributing](CONTRIBUTING.md), [Windows verification](docs/VERIFY_ON_WINDOWS.md) and [upgrade compatibility](docs/REBRANDING.md).

See the [privacy policy](PRIVACY.md) for local storage and microphone calibration.

See [publishing updates](docs/PUBLISHING.md) for the maintainer release procedure.
