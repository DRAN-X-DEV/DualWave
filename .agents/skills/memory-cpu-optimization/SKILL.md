---
name: memory-cpu-optimization
description: Reduce DualWave memory, allocation, GC and CPU cost without harming real-time audio, synchronization or UI responsiveness. Use when investigating working set, allocations, processor usage, buffers, pooling or idle spin.
---

# Memory and CPU Optimization

## Workflow

1. Measure the actual scenario in Release: idle, steady playback, both outputs, calibration, device loss/reconnect and UI open/closed. Record CPU, allocation rate, GC pauses, working set and missed audio blocks.
2. Use `dotnet-counters` to identify runtime-level pressure and `dotnet-trace`/Visual Studio profiler to attribute hot work. Distinguish retained memory from high allocation churn.
3. Set a target and preserve the capture. Make a focused change and repeat the same workload before accepting it.

## Real-time rules

- Preallocate bounded audio buffers and rings. Keep block processing allocation-free and avoid unpredictable GC, locks, logging, LINQ/enumerators, task creation and device queries in critical loops.
- Make buffer capacity, overflow/underflow policy and ownership explicit. A pool is safe only when every lease is returned exactly once and no consumer retains it after return.
- Avoid unbounded queues, repeated large-array allocation and busy polling. Idle behavior should consume negligible CPU.
- Keep DSP scalar/SIMD changes equivalent within documented tolerances and test extreme rates/block sizes.
- Do not force GC, disable safety checks, change GC mode or pin memory globally as a speculative fix.

## References

- [dotnet-counters](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-counters)
- [dotnet-trace](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-trace)
- [WASAPI event-driven buffering](https://learn.microsoft.com/windows/win32/coreaudio/event-driven-buffering)
