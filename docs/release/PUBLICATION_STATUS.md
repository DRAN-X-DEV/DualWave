# Windows release status

Updated 2026-12-21.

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

## Remaining qualification (2026-12-21)

The published tag `v0.9.0-beta.6` points to `89cd8b1eb7e164aadc692009e633549ae85ebdd7`. Its [source CI](https://github.com/DRAN-X-DEV/DualWave/actions/runs/48151639752) and [Windows packaging CI](https://github.com/DRAN-X-DEV/DualWave/actions/runs/48151639676) succeeded. Neither run executes the full deployment lifecycle on a clean offline VM or measures physical audio.

- The operator's offline-install, playback and normal default-restoration confirmations are recorded above. A detailed clean-profile first-launch, portable launch, prior-version upgrade, cancellation/rollback and uninstall record for the exact published assets is still required.
- Historical echo, crackling/distortion and dropout reports have not been individually closed by a recorded exact-candidate listening and timing test. Retest Realtek + Croma, including at least 60 minutes of playback, independent levels, reconnect, sleep/resume and abnormal exit.
- Windows 10 deployment and physical ARM64 compatibility remain unverified. Do not claim stable qualification or expand platform claims from source CI alone.
- Use the [exact-candidate acceptance procedure](VERIFY_ON_WINDOWS.md#exact-candidate-beta-acceptance) and record asset hashes, Windows build and test evidence. Do not replace existing published binaries merely because source has been reconciled.
