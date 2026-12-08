---
name: bluetooth-audio-synchronization
description: Develop DualWave's Bluetooth audio synchronization, per-device drift correction, latency measurement, microphone calibration, and reconnect alignment. Use when changing Bluetooth timing, A/V lag estimates, resampling control or synchronization diagnostics.
---

# Bluetooth Audio Synchronization

## Model and limits

DualWave synchronizes two independently clocked render paths. Bluetooth transport and buffering add device-dependent latency that the application cannot remove. Distinguish alignment between speakers from alignment with video; document which value is measured and which is assumed. A/V estimates must not imply that browser video is shifted.

Windows exposes Bluetooth Classic stereo playback through A2DP and hands-free audio through HFP; profile availability/selection varies by Windows version and device. DualWave is a playback router and must not open a Bluetooth microphone or force a communications profile just to measure timing.

## Synchronization workflow

1. Trace capture timestamps/packet cadence, each output FIFO, resampler, drift controller, render buffer and calibration path. Keep a separate controller per output clock.
2. Define the error sign, units, update cadence, deadband, slew limit, correction bounds and reset behavior before changing a controller.
3. Correct slow clock drift with bounded smooth rate adaptation. Never hide a sustained underrun or gross latency mismatch behind aggressive resampling.
4. Calibrate against the actual two acoustic paths. Reject low-confidence/ambiguous correlations, store measurement provenance, and retain a safe manual adjustment.
5. On disconnect/reconnect, re-prime buffers and reset or reacquire estimator state deliberately. Avoid carrying stale delay measurements across a changed device/profile.
6. Verify deterministic synthetic drift cases, calibration edge cases and disconnect simulations. Separate DSP/simulated evidence from listening or hardware evidence.

## Diagnostic language

Report measured latency, assumed Bluetooth latency, estimated total A/V lag and inter-output skew as separate concepts. Include device/profile and measurement status when available. Never claim universal Bluetooth latency or exact lip-sync from a single calibration.

## References

- [Bluetooth Classic audio profiles and endpoint selection](https://learn.microsoft.com/windows-hardware/drivers/bluetooth/bluetooth-classic-audio)
- [WASAPI stream timing and invalidation](https://learn.microsoft.com/windows/win32/coreaudio/wasapi)
- [NAudio WASAPI buffer and latency notes](https://github.com/naudio/NAudio/blob/v2.2.1/Docs/WasapiOut.md)
