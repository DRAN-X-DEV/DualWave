---
name: windows-audio-engineering
description: Engineer DualWave's Windows Core Audio capture and render engine, endpoint lifecycle, WASAPI threads, device notifications, and recovery. Use when changing Windows audio APIs, renderers, capture sources, device reconnection, or audio-engine lifecycle.
---

# Windows Audio Engineering

## Project map

- `src/DualWave.Windows/Wasapi/`: WASAPI capture/render adapters, endpoint catalog and renderer selection.
- `src/DualWave.Windows/Lifecycle/`: device changes, Bluetooth state and default-device recovery.
- `src/DualWave.Core/Engine/`: platform-independent processing and output state.
- `tests/DualWave.Windows.Tests/`: Windows adapter and lifecycle tests; `scripts/tools/DualWave.Probe/` contains hardware probes.

## Change workflow

1. Trace the complete path from endpoint discovery through open, start, buffer transfer, stop, dispose and reopen. Record which thread owns each COM/NAudio object and event.
2. Confirm the selected endpoint ID, format, channel count, sample rate, share mode, buffer period and fallback renderer. Treat requested latency as a request, not a guarantee.
3. Keep capture, each output renderer and supervisory recovery independently cancellable. A Bluetooth failure must not block the laptop path. Keep retries bounded and observable.
4. Handle endpoint invalidation as a lifecycle transition: stop using the invalid client, release its interfaces, re-enumerate/reopen according to endpoint-selection policy, and publish a recoverable state.
5. Make start/stop/dispose idempotent, detach notifications, join owned threads with bounded waits, and avoid disposing resources still used by a worker.
6. Add focused fake-backed lifecycle tests and update a Windows hardware procedure if the behavior depends on a real driver/device.

## Real-time constraints

- Keep disk/UI/network operations, blocking locks, synchronous device discovery and unbounded retries out of audio servicing loops.
- Preallocate buffers and use bounded queues. Keep exception recovery from spinning; log compact, rate-limited diagnostics outside the critical loop where possible.
- Use MMCSS only for the actual time-sensitive worker and release its registration when that worker exits. Do not raise arbitrary application threads to real-time priority.
- Preserve the distinction between shared-mode audio-engine timing and exclusive-mode hardware timing. Validate format negotiation and buffer behavior on supported devices.

## Verification references

- [WASAPI overview](https://learn.microsoft.com/windows/win32/coreaudio/wasapi)
- [Recovering from an invalid device](https://learn.microsoft.com/windows/win32/coreaudio/recovering-from-an-invalid-device-error)
- [MMCSS](https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service)
- [NAudio 2.2.1 WASAPI documentation](https://github.com/naudio/NAudio/tree/v2.2.1/Docs)

Use Microsoft Learn for Windows API guarantees and Context7's NAudio documentation for wrapper-specific behavior. Recheck version-specific details when packages change.

## Routing and Bluetooth synchronization

- Lite mode uses Windows' Bluetooth default output and mirrors loopback to the laptop; DualWave cannot independently process or delay the Windows-owned Bluetooth stream. Full mode captures an existing virtual cable and renders two controlled outputs. Never install/download a driver or route the cable as an audible output.
- Match endpoints by stable ID and keep friendly names for presentation. Define routes for active, missing, muted, soloed and disconnected outputs. One output's failure must not stop the other. Preserve endpoint-volume semantics and avoid applying gain twice.
- Track capture cadence, each output FIFO, resampler, drift controller, renderer and calibration path. Define units, sign, cadence, deadband, slew and reset behavior. Bound rate correction; do not conceal underruns or gross mismatch.
- Distinguish measured inter-output skew, assumed Bluetooth transport latency and estimated A/V delay. Do not imply browser video is shifted or radio delay is removed. Reject ambiguous calibration, record provenance and preserve manual adjustment.
- On disconnect/profile change, re-prime and reacquire timing state. Test deterministic drift/calibration/reconnect cases; hardware claims require the Windows procedure.
