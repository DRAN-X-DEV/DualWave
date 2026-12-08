---
name: wasapi-audio-routing
description: Maintain DualWave's WASAPI endpoint selection, Lite and Full capture modes, stereo routing, per-output state, level controls and fallback behavior. Use when changing audio routing plans, device selection, capture/render topology or mode selection.
---

# WASAPI Audio Routing

## DualWave routing contract

- Lite mode uses Windows' Bluetooth default output and captures its loopback to render a delayed, level-matched laptop copy. DualWave cannot independently process or delay the Windows-owned Bluetooth stream in this mode.
- Full mode captures the virtual cable and renders two independently controlled outputs. DualWave does not install or download the cable driver.
- The application requires two output slots (laptop and Bluetooth) in the Full engine. Never route the capture cable back as an audible output.
- Keep endpoint identity separate from display names. Match by stable endpoint ID; use normalized display information only for presentation and user selection.

## Routing change procedure

1. Trace endpoint enumeration, classification, user choice, mode selection and `RoutingPlan` publication. Check `CaptureModeSelector`, `RoutingPlan`, `DeviceSelection` and the host services.
2. State the route matrix for active, absent, muted, soloed and disconnected outputs. Define the fallback for every transition.
3. Keep one output's reconnect/error state independent from the other. Do not let a missing Bluetooth endpoint stop a healthy laptop output.
4. Preserve volume semantics and avoid applying compensation twice when endpoint loopback already includes endpoint volume.
5. Keep channel/sample-format conversion explicit. Test mono, stereo, silent packets and changed sample rates.
6. Cover route decisions with Core tests; use Windows integration tests or probes for actual WASAPI behavior.

## Failure cases to account for

- Endpoint removed, disabled, renamed, changed default or reconfigured while streaming.
- Virtual cable missing or selected as an audible output.
- Bluetooth output not connected, changing profile, or temporarily unavailable.
- Loopback event signaled with no packet, silent packet, capture gap, and an output that recovers later.
- Settings refer to a stale ID or a duplicate/ambiguous friendly name.

## References

- [WASAPI overview and shared/exclusive mode](https://learn.microsoft.com/windows/win32/coreaudio/wasapi)
- [Recovering from an invalid device](https://learn.microsoft.com/windows/win32/coreaudio/recovering-from-an-invalid-device-error)
- [NAudio WASAPI output behavior](https://github.com/naudio/NAudio/blob/v2.2.1/Docs/WasapiOut.md)
- [NAudio loopback capture behavior](https://github.com/naudio/NAudio/blob/v2.2.1/Docs/WasapiLoopbackCapture.md)
