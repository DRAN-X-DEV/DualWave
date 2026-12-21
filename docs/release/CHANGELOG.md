# Changelog

All notable changes to DualWave are documented in this file.

## 0.9.0-beta.6 — Public prerelease (2026-12-08 UTC)

- Reopen capture after Windows invalidates its stream, preserving the default device when the route stays the same.
- Defer releasing audio resources while a stalled worker may still be using them.
- Preserve legacy installer files until the new payload installs.
- Verify the packaged source revision in CI and checksum all distribution assets.
- The public beta is qualified for distribution, not a stable release; detailed acoustic and deployment lifecycle checks remain outstanding.

## 0.9.0-beta.5 — Candidate

- Open directly to Home and keep output selection in Settings.
- Keep the Windows default output when switching latency profiles on the same route.
- Store packaging evidence and previous downloads outside the source workspace.

## Unreleased

- Added a website FAQ and comparisons, clarified platform qualification, and added a public download manifest validated against the README and website in CI.

- Improved search and social metadata on the project website and added clear access to the public source preview.

- Added a one-click local packaging entry point and a dedicated ignored `dist/` folder for verified candidate packages.
- Added a preview-first cleanup helper for reproducible ignored project build caches. Existing release evidence and backups are retained.

## 0.9.0-beta.3 — Candidate

- Removed the Home output picker and sound-check buttons. Both output selectors remain in Settings.
- Removed the idle render loop for the output Windows already plays in direct mode.
- Corrected resampler bandwidth and output buffer sizing for mismatched sample rates.
- Adjusted the estimated Bluetooth alignment delay to account for buffering on the mirrored path.
- Added separate capture discontinuity, renderer underrun and dropped-frame diagnostics.
- Physical playback and clean offline installation verification remain pending.

## 0.9.0-beta.2 — In development

- Retargeted the application, tests, and build tools to .NET 10 LTS.
- Prepared a single offline x64 installer containing the application and its
  local desktop runtime. The portable package contains the same application files.
- Added checks for the bundled runtime and byte-for-byte Windows SDK projections.

## [0.9.0-beta] — 2026-12-07 (planned first public beta)

- Lite-first Windows release; no VB-CABLE driver is bundled or installed
- Full mode uses a virtual cable already installed by the user; Lite mode needs no driver
- Windows 10 and Windows 11, x64
- Form-factor-based laptop speaker detection (Realtek, Intel SST, AMD, Conexant, Cirrus)
- Manual delay control is available; automatic two-output calibration is Full-mode only
- Copy diagnostics button, issue template, compatibility matrix
- Shared diagnostics omit device names and identifiers, Bluetooth addresses, machine names, file paths, and raw logs
- Candidate packages include SHA-256 checksums, third-party license notices, and a Windows app SBOM.
- GitHub Actions use pinned revisions, read-only build permissions, and a separate draft release job.
- Beta installers are unsigned. Windows may display a reputation warning.

## [v2-working] — 2026-12-05

- Two-output engine: laptop speakers + one Bluetooth speaker (Croma 10W CRSP1520)
- VB-CABLE loopback capture with keep-alive, S1–S5 renderer fallback
- DSP presets, dialogue routing, mid/side widening, Haas delay, reverb, night compressor, bass enhancer, limiter
- Two-burst microphone calibration (230.3 ms inter-speaker delta, 5/5 consistent)
- Graphite-and-silver WPF UI, setup wizard, tray popover, autostart, crash-safe defaults
- 106 automated tests (87 Core, 19 Windows)
- Idle CPU reduced to 3.85% of one core

See the [architecture traceability matrix](../architecture/TRACEABILITY.md) for current requirements and verification status.
