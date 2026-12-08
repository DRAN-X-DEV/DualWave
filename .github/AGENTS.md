# DualWave agent guidance

DualWave is a Windows .NET 10 WPF application that routes Windows audio to two playback outputs. Read `README.md` and relevant architecture or verification documents under `docs/` before changing behavior. Preserve offline operation, no telemetry, endpoint-based automatic routing, independent output recovery, stable endpoint IDs, settings compatibility and honest Bluetooth latency limits.

Environment/tool inventory: `docs/development/DEVELOPMENT_SETUP.md`. Current quality results: `docs/development/CODE_QUALITY.md`. Performance evidence and limits: `docs/development/PERFORMANCE_BASELINE.md`.

## Project skills

Load the matching skill from [the project skill directory](.agents/skills/) for its area. Run project commands from the repository root. Combined skills retain the unique guidance of related topics:

- `windows-audio-engineering`: WASAPI, endpoint selection, Lite/Full routing, Bluetooth synchronization, capture/render lifecycle and recovery.
- `audio-dsp-engineering`: filters, resampling, dynamics, calibration DSP and presets.
- `windows-native-ui-development`: WPF, accessibility, keyboard/screen-reader access, themes, scaling and tray behavior.
- `multithreading-concurrency`: ownership, cancellation, shared state, event lifetime and races.
- `automated-testing-debugging`: tests, probes, reproductions, crash/hang diagnosis and resource-leak investigation.
- `dotnet-performance-optimization`: CPU, memory, allocations, audio deadlines, profiling and package-size measurement.
- `csharp-dotnet-development`: C#/.NET APIs, project boundaries and framework compatibility.
- `code-quality-audit`: safe cleanup, duplication, production review and regression analysis.
- `dependency-management`: dependency provenance, licenses, security and offline/privacy review.
- `release-quality-gate`: publish, installer, archive, upgrade/uninstall and release verification.
- `safe-feature-updates`: cross-layer changes that preserve behavior, settings and recovery.

## Working rules

- Compare existing or reusable DSP with a reproducible reference before adopting it. Review source revision, dependencies, license and dataset provenance; record decisions and measurement limits in `docs/architecture/AUDIO_RESEARCH.md`.
- Inspect `git status` before editing. Keep changes scoped and preserve existing user edits. Keep portable logic in Core, OS integration in Windows/App, and development tools outside the shipping dependency graph.
- Keep UI, disk, network, blocking waits, unbounded work and avoidable allocations off audio servicing paths. Dispose endpoint resources deterministically and isolate failures per output.
- Keep the product offline. Reject telemetry, remote configuration, auto-update, driver download/install and new permissions unless the product requirement changes explicitly.
- Verify Windows API and package behavior against Microsoft Learn and Context7. Never claim Bluetooth radio latency is eliminated or mistake simulation/microbenchmarks for hardware evidence.
- For significant changes run `scripts/build/quality-check.ps1` or its supported equivalent: Release build, analyzers, formatting, tests and vulnerability audit. Add focused tests for behavior changes. Record unavailable hardware checks as NOT RUN.
- Before release require a clean build, full quality gate, offline check, installer smoke/upgrade/uninstall review, physical-device verification, performance profile, size comparison and privacy/security/code review. Preserve existing settings and rollback behavior.