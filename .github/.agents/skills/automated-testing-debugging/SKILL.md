---
name: automated-testing-debugging
description: Design and debug DualWave's Core unit tests, Windows adapter tests, integration tests, probes and hardware verification. Use when reproducing bugs, adding tests, investigating failures or validating audio behavior.
---

# Automated Testing and Debugging

## Test layers

- `tests/DualWave.Core.Tests`: deterministic routing, DSP, resampling, settings and state-machine tests. Prefer this layer for policy and math.
- `tests/DualWave.Windows.Tests`: adapter/lifecycle integration with fakes and Windows-targeted behavior.
- `scripts/tools/DualWave.Probe`, `scripts/tools/DriftSim`, `scripts/tools/ToneGen`: explicit diagnostics, measurements and reproducible signal generation.
- `docs/release/VERIFY_ON_WINDOWS.md`: real endpoint, Bluetooth, installer and listening checks. Simulated tests do not prove hardware compatibility.

## Workflow

1. Reproduce first and capture the diagnostic context: OS/build, mode, endpoint IDs/types, sample rate, renderer strategy, settings and relevant logs. Redact personal identifiers.
2. Reduce the issue to a deterministic test at the lowest layer that expresses the bug. Use injected interfaces/fakes instead of ambient audio hardware for unit tests.
3. Assert observable behavior and lifecycle outcomes, not private implementation details. Include timeout/cancellation and cleanup behavior for asynchronous/device cases.
4. For timing/DSP, use deterministic generated signals and explicit units/tolerances. For device behavior, document exact hardware and mark results as machine-specific.
5. Run only the focused tests first; expand to the full suite when the user asked for validation or the change warrants it. Report exact commands and results.

## Debugging discipline

- Preserve the failing logs and state transitions. Avoid swallowing new errors; report enough context to diagnose without dumping user paths or device serials.
- Never make a timing assertion against wall-clock jitter unless the test is designed for a real-time environment.
- Keep tests independent of network availability and do not add telemetry, downloads or real user devices as test prerequisites.

For crashes, hangs, audio dropouts or leaks, capture a minimal reproduction first; record OS/build, route mode, renderer, sample rate and redacted endpoint types. Use counters/traces for CPU and scheduling, dumps for crash/hang/retention analysis, and ETW for system scheduling. Compare repeated start/stop and reconnect cycles; distinguish cached objects from retained resources. Store traces and dumps locally, redact identifiers before sharing, and remove sensitive captures when finished.

Use `dotnet-counters` for live CPU/GC/exception trends, `dotnet-trace` for managed stacks and runtime activity, `dotnet-dump`/`dotnet-gcdump` for crash or retention analysis, and Process Explorer/Monitor for handles, modules and file/registry behavior. Use PerfView or WPR/WPA for ETW scheduling and heap evidence when available. Do not force GC to mask a leak.
