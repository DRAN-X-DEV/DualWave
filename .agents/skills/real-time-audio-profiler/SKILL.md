---
name: real-time-audio-profiler
description: Measure DualWave audio deadlines, processing cost, underruns, dropouts, drift and scheduling without confusing synthetic results with physical-device evidence. Use for audio-thread or synchronization performance work.
---

# Real-Time Audio Profiler

## Capture plan

1. Define the workload and hardware: Windows build, CPU/power mode, capture source, sample rate/block size, output devices/profile, renderer strategy, DSP preset and run duration.
2. Record idle baseline and active playback separately. Include both-output operation, calibration, disconnect/reconnect and repeated start/stop when relevant.
3. Use DualWave counters/diagnostics for packet gaps, underruns, reconnects, queue depth and drift. Use `dotnet-counters`/`dotnet-trace` for managed CPU/GC and WPR `Audio`/`CPU` profiles for Windows scheduling; analyze ETW with WPA/PerfView where available.
4. Use BenchmarkDotNet only for isolated Core/DSP throughput and allocation comparisons in Release. It cannot measure actual Bluetooth radio latency, acoustics, WASAPI scheduling or end-to-end synchronization.
5. Change one variable, repeat the same capture, compare distributions and error counts, and verify signal quality with probes and physical listening where applicable.

## Metrics to record

Idle and active CPU, working set, allocation/GC rate, process startup, per-block DSP time, capture gaps, renderer underruns/dropouts, FIFO depth, resampler correction, calibrated inter-output skew, measured/assumed Bluetooth latency and artifact sizes.

## Rules

- Do not run intrusive profilers on the deadline thread or infer glitches solely from average CPU.
- Keep MMCSS/scheduling changes separate from DSP changes and compare audio output.
- State which values are synthetic, device-measured, assumed or unmeasured. Never generalize a single Bluetooth setup to all hardware.
- Keep all captures local unless the user explicitly approves sharing.

## References

- [WPR/WPA Windows Performance Toolkit](https://learn.microsoft.com/windows-hardware/test/wpt)
- [dotnet-counters](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-counters)
- [WASAPI](https://learn.microsoft.com/windows/win32/coreaudio/wasapi)
