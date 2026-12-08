# DualWave Code Quality and Release Checks

## Latest pull-request verification — 2026-12-08

[GitHub Actions run](https://github.com/DRAN-X-DEV/DualWave/actions/runs/48125112345) for commit `a93c4ad` on `codex/maximum-safe-cleanup`:

| Check | Result | Evidence |
|---|---|---|
| Release build and analyzers | Pass | Windows job built `DualWave.sln` in Release with NuGet auditing enabled. |
| NuGet vulnerability audit | Pass | `NuGetAudit=true`, `NuGetAuditMode=all`; build completed successfully. |
| Automated tests | Pass | 152 Core + 27 Windows = 179 passed; 0 failed or skipped. |
| Installer and portable package | Pass | Pinned Inno Setup 6.7.3 installed and `scripts/build/package.ps1` completed. |
| Package validation | Pass | Checksum manifest, CycloneDX SBOM and third-party notices verified; combined uploaded artifacts: 139,814,917 bytes. |
| Formatting verification | Not run | The workflow does not run `dotnet format`; the previous local result is recorded below. |
| Offline install/uninstall and physical playback | Not run | These require an isolated Windows profile and owner hardware verification. |

The local machine has .NET SDK 8.0.428 and cannot use the repository-pinned 10.0.404 SDK. Build, test and package validation ran on GitHub's Windows runner.

## Current verification — 2026-12-07

| Check | Result | Evidence |
|---|---|---|
| Release build | Pass | `dotnet build DualWave.sln -c Release --no-restore --nologo`: 0 warnings, 0 errors. App, Core, and Windows assemblies are named `DualWave`, `DualWave.Core`, and `DualWave.Windows`; source namespaces remain `DualWave.*` for compatibility. |
| Focused Lite calibration regression | Pass | `dotnet test tests/DualWave.Windows.Tests/DualWave.Windows.Tests.csproj -c Release --no-build --filter FullyQualifiedName~Acoustic_calibration_is_rejected_when_an_output_is_a_silent_sink --nologo`: 1/1. |
| Full Core and Windows tests | Pass | `./scripts/build/quality-check.ps1`: Core 140/140; Windows 27/27; total 167. |
| Built-in analyzer/build diagnostics | Pass | The quality script Release build completed with 0 warnings and 0 errors. |
| NuGet vulnerability audit | Pass | Quality script checked all solution projects with current NuGet sources; no vulnerable packages reported. |
| Formatting verification | Fail | Quality script exits 1 because `dotnet format --verify-no-changes` reports 160 `WHITESPACE` diagnostics across 12 files. No blanket formatter rewrite was applied to the user-owned working tree. |
| Self-contained publish and portable ZIP | Pass | Isolated package stage; executable 96,592,130 bytes, ZIP 90,393,421 bytes. No PDBs or developer tools in the portable archive. See [size comparison](../release/SIZE_COMPARISON.md). |
| Installer compilation | Pass | Inno Setup 6.7.3 successfully compiled `DualWave-Setup.exe` (90,182,293 bytes) from `scripts/installer/dualwave.iss`; VB-CABLE bundling default remains off. |
| Extracted portable launch | Pass | Extracted `DualWave.exe` opened one WPF window titled “DualWave” and reached Lite status on the detected Realtek and Croma endpoints. This is a launch check, not a listening, sync, or compatibility pass. Temporary process was stopped. |

The full machine-readable report is `artifacts/quality/20261207-150341/quality-report.md`. The package stage used `%TEMP%\DualWaveBetaBuild-20261207-150433`.

## Verification still required

- A physical listening check, Bluetooth disconnect/reconnect, profile changes, sleep/resume, service interruption, sustained drift, and route stability require owner hardware time. The latest device listing has a Croma speaker and Realtek laptop output but no VB-CABLE, so Full-mode route/calibration checks are unavailable here.
- A clean installer upgrade/uninstall check needs a disposable Windows profile or VM. This machine has an existing DualWave installation at `%LocalAppData%\Programs\DualWave`; the new installer was compiled but not run against that live installation.
- `--tray-test` was not run because `%AppData%\DualWave\tray-test.txt` already exists and the test would overwrite it.
- Idle/active CPU, RAM, WPF startup time, repeated start/stop resource behavior, and long-running audio deadline/dropout metrics are not established by the isolated DSP microbenchmarks. Do not attach a profiler to the audio probe.
- No remote or authenticated `gh` CLI is configured. No release was created, and no commit or push was made.

## Formatter findings

The current formatter diagnostics affect `src/DualWave.App/Services/RealAudioHost.cs`, `src/DualWave.App/Services/TrayController.cs`, `src/DualWave.App/Views/MainWindow.xaml.cs`, `src/DualWave.Core/Dsp/DspPreset.cs`, `src/DualWave.Core/Settings/TuningStore.cs`, `src/DualWave.Windows/Wasapi/WasapiRenderEndpoint.cs`, five Core test files (`CoreTests`, `M0ScaffoldTests`, `RenderStrategyTests`, `RoutingPlanTests`, `V2RefactorTests`), and `scripts/tools/ToneGen/Program.cs`. These are whitespace-only findings. Review and format in a separate focused change so existing V3 edits remain reviewable.

## Permanent review rules

- Never remove code solely from unused-code output. Check reflection, XAML bindings/resources, serialization, native interop, event callbacks, public API, and runtime discovery first.
- Review allocations, thread ownership, deadlines, disposal, exception behavior, endpoint recovery, settings compatibility, security, and installer rollback when relevant.
- Do not claim performance improvements without comparable measurements.
- Keep test coverage, benchmark, analyzer, and developer-tool dependencies outside the shipped app project graph.
- Keep tests offline and deterministic; physical audio claims require the Windows hardware procedure in `docs/release/VERIFY_ON_WINDOWS.md`.
