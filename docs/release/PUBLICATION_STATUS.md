# Windows release status

Updated 2026-12-09.

## Current release

DualWave **0.9.0-beta.6** is publicly available for Windows 11 x64:

- [Download the installer](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/DualWave-Setup-x64.exe) — 56,840,031 bytes (54.2 MiB).
- [Download the portable ZIP](https://github.com/DRAN-X-DEV/DualWave/releases/download/v0.9.0-beta.6/DualWave-Portable-x64.zip) — 83,918,751 bytes (80.0 MiB).
- [Release notes and all assets](https://github.com/DRAN-X-DEV/DualWave/releases/tag/v0.9.0-beta.6).

Both packages include the .NET Desktop Runtime. The unsigned installer may trigger a Windows SmartScreen warning.

## Verification

- The uploaded package SHA-256 values match the release checksum manifest.
- The portable package was extracted and its WPF gallery launched on the development host.
- The project operator confirmed that the manual offline-install, playback, and Windows-default restoration checks completed successfully.
- Automated and hosted CI results for this candidate are recorded in the [release notes](https://github.com/DRAN-X-DEV/DualWave/releases/tag/v0.9.0-beta.6).

Physical playback and Bluetooth timing can vary by device and Windows audio profile. See the [Windows verification procedure](VERIFY_ON_WINDOWS.md) and [compatibility notes](../user-guide/COMPATIBILITY.md). [Earlier candidate evidence](https://github.com/DRAN-X-DEV/DualWave/blob/1c380f1c7f0161345f332caaafcc3d8d027a9864/docs/release/PUBLICATION_STATUS.md) is available in the repository history.
