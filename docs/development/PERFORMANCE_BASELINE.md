# DualWave Performance and Size Baseline

Baseline date: 2026-12-07. This is a local-machine snapshot, not a cross-device claim.
The publish-size table below is a historical pre-symbol-removal run. Current
post-rebrand package measurements and component comparisons are in
[SIZE_COMPARISON.md](../release/SIZE_COMPARISON.md).

## Environment

- Windows 11 Home Single Language, build 26300.9974, x64.
- Intel Core i7-13650HX, .NET SDK 8.0.428, runtime .NET 8.0.34.
- Release configuration, `win-x64`, self-contained, single-file, ReadyToRun, native library self-extraction and single-file compression enabled (same publish switches as `scripts/build/package.ps1`).
- Existing artifacts were preserved; output was staged under `%TEMP%\DualWaveSetupAudit-20261207-025510`.

## Publish and archive sizes

| Artifact | Bytes | MiB |
|---|---:|---:|
| `DualWave.exe` | 96,590,011 | 92.12 |
| Total publish directory (6 files) | 96,794,238 | 92.31 |
| Portable ZIP | 90,519,370 | 86.33 |
| Installer | Not produced | Inno compilation failed on invalid `VersionInfoProductVersion` in the current user-edited installer script |
| Installed footprint | Estimated 96,794,238 bytes before filesystem overhead | Estimate from the staged files the installer source intends to copy; install/uninstall was not run |

The publish folder also contains `DualWave.Core.pdb` (53,252 bytes), `DualWave.pdb` (103,480 bytes), `DualWave.Windows.pdb` (44,852 bytes), `tuning.default.json` (1,359 bytes) and `Assets/dualwave.svg` (1,284 bytes). No BenchmarkDotNet, Coverlet, ILSpy or diagnostic-tool payload was found in the publish output.

## DSP microbenchmarks

BenchmarkDotNet 0.15.8, Release, .NET 8.0.34, workstation GC, on this CPU:

| Microbenchmark | Mean per 480-frame stereo block | StdDev | Managed allocation |
|---|---:|---:|---:|
| Biquad stereo block | 4.816 µs | 0.085 µs | 0 B |
| Lookahead limiter block | 1.905 µs | 0.033 µs | 0 B |

These benchmarks measure only the isolated Core methods with preallocated data. They do not measure WASAPI scheduling, end-to-end engine cost, Bluetooth radio delay, acoustics, output clock drift, dropouts or user-perceived synchronization. Use the same machine, build, power mode and benchmark source for future comparisons.

## Current staged package and publish comparison

The 2026-12-08 release-profile rebuild on the same machine measured the self-contained
ReadyToRun executable at 96,592,145 bytes (92.12 MiB), the portable ZIP at 90,397,578
bytes (86.23 MiB), and the compiled installer at 90,180,745 bytes (85.96 MiB). The
package contains no PDBs, tests, or developer tools. It includes third-party notices
and the Inter font license. Historical alternate publish measurements remain in
[SIZE_COMPARISON.md](../release/SIZE_COMPARISON.md).
A self-contained single-file build without ReadyToRun measured 79,331,888 bytes
(75.66 MiB). A framework-dependent single-file measured 28,614,206 bytes
(27.29 MiB) and requires the .NET 8 Windows Desktop Runtime. Full publish modes,
component attribution, and migration trade-offs are recorded in
[SIZE_COMPARISON.md](../release/SIZE_COMPARISON.md).

## Not measured in this setup

Idle/active DualWave CPU and RAM, startup time, real capture/render block deadline margins, underrun/dropout frequency, microphone calibration, inter-output skew and Bluetooth A/V latency require a running audio session and physical devices. No output device/default was changed and no hardware pass is claimed. Follow `docs/release/VERIFY_ON_WINDOWS.md` and record the exact speaker, Bluetooth profile, OS build and measurement method.

`wpr.exe` is available with `Audio`, `CPU`, `DotNET` and `Heap` profiles; PerfView 4.0.2 and .NET counters/trace/dump tools are installed. WPA is absent and requires a Windows ADK/WPT install, which was deferred pending administrator approval.

## Next size/performance work

- Compare startup time and early CPU/memory for the self-contained ReadyToRun and no-ReadyToRun builds; retain self-contained deployment until the measured trade-off is acceptable.
- Run install, in-place upgrade from DualWave, autostart preservation, uninstall, and default-device recovery in a disposable profile or VM before release.
- Capture real idle/active CPU, memory, packet gaps, output drift, sync and listening results on physical hardware before making claims.
- Keep trimming and Native AOT disabled; WPF compatibility makes those unsafe here. Do not change compression or add obfuscation without compatibility, performance and security measurements.
