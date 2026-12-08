# DualWave agent guidance

DualWave is a Windows .NET 10 WPF application that routes Windows audio to a laptop output and a Bluetooth output. Read `README.md` and the relevant architecture or verification documents under `docs/` before changing behavior. Preserve the offline, no-telemetry product contract and select routing automatically according to endpoint capabilities.

Environment/tool inventory: `docs/development/DEVELOPMENT_SETUP.md`. Quality gates and current findings: `docs/development/CODE_QUALITY.md`. Performance measurements and evidence limits: `docs/development/PERFORMANCE_BASELINE.md`.

## Project skills

Load the matching project skill from `.agents/skills/` whenever the task touches its area. Combine skills when a change crosses boundaries:

- Windows Core Audio engine, endpoint lifecycle, capture/render threads: `windows-audio-engineering`.
- Endpoint selection, Lite/Full behavior, channel routing, volume and recovery: `wasapi-audio-routing`.
- Bluetooth endpoint behavior, drift, latency estimation, calibration or synchronization: `bluetooth-audio-synchronization`.
- Filters, resampling, dynamics, spatial processing or DSP presets: `audio-dsp-engineering`.
- Audio callback timing, underruns, thread scheduling or performance traces: `real-time-audio-profiler`.
- Managed runtime, concurrency or latency optimization: `dotnet-performance-optimization`.
- C# language, .NET project structure, architecture or API usage: `csharp-dotnet-development`.
- Shared state, task/thread ownership, cancellation or races: `multithreading-concurrency`.
- WPF/XAML, dispatcher, accessibility or window/tray behavior: `windows-native-ui-development`.
- Usability, keyboard/screen-reader access or scaling: `accessibility-usability`.
- Unit/integration tests, probes, diagnostics or reproduction of failures: `automated-testing-debugging`.
- Root-cause analysis, crash/hang investigation, dumps or resource leaks: `advanced-debugging`.
- Allocation, buffer, CPU, GC or working-set changes: `memory-cpu-optimization`.
- Assembly/resource/installer size or publish-mode comparisons: `binary-size-optimization`.
- Data handling, permissions, diagnostics, dependencies or network/privacy changes: `security-offline-privacy`.
- Package selection, version pins, licenses, advisories or dependency footprint: `dependency-management`.
- Release workflow, self-contained publish, portable archive, Inno Setup, signing or uninstall: `windows-installer-packaging`.
- Review requests or pre-release inspection: `production-code-review`.
- Static analysis, dead-code/duplicate-code review or refactoring simplification: `code-quality-audit`.
- Significant changes, release readiness, or the final quality checklist: `release-quality-gate`.
- Any feature change that must preserve existing behavior, settings compatibility or recovery: `safe-feature-updates`.

## Working rules

- Compare existing and reusable DSP against a reproducible reference before adopting it. Review the exact source revision, dependencies, license terms and dataset provenance. Record decisions and measurement limits in docs/architecture/AUDIO_RESEARCH.md.

- Inspect `git status` before editing. Do not overwrite, revert, or stage unrelated user changes. Keep edits scoped to the request.
- Follow the existing Core / Windows / App / tests separation. Keep platform APIs in `DualWave.Windows` or `DualWave.App`; keep portable DSP and routing logic in `DualWave.Core` where practical. Keep benchmarks, coverage collectors and developer tools outside the app publish graph.
- Treat audio callbacks and render/capture loops as deadline-sensitive. Keep UI, disk, network, blocking waits, unbounded work and avoidable allocations off those paths.
- Keep device failure isolated per output, dispose endpoint resources deterministically, and preserve default-device recovery semantics.
- Keep the product offline. Any proposed network access, telemetry, auto-update, driver download/install or new permission must be rejected unless the user explicitly changes the product requirement.
- Verify current platform/library details against Microsoft Learn and Context7 before relying on API behavior. Prefer primary documentation; record useful links in the relevant skill.
- Do not claim Bluetooth radio latency is eliminated. Keep estimates, assumptions and measurement provenance explicit.
- For significant implementation changes, run `build/quality-check.ps1` or its supported equivalent: Release build, built-in analyzer/build diagnostics, formatting verification, automated tests, and dependency vulnerability audit. Add focused tests for behavior changes. If the user asks for code changes without verification, state checks not run; hardware claims require the documented Windows hardware procedure.
- Do not delete code solely because a static analyzer reports it as unused. Check XAML bindings, reflection, serialization, native interop, event subscriptions, public API and runtime discovery first.
- Never treat a microbenchmark as a hardware audio result. Compare before/after under matching conditions and preserve audio correctness.
- Keep development-only analyzers, tools, coverage collectors and benchmark dependencies out of the app publish and installer dependency graph.
- For installer or device-default changes, inspect install, upgrade, crash-recovery, uninstall and rollback paths before concluding the change is safe.
- Before a production release, require a clean Release build, quality script, offline test, installer smoke test, physical-device compatibility check, performance profile, binary-size comparison, privacy/security review and code review. Record unavailable hardware checks as blockers, not passes.
