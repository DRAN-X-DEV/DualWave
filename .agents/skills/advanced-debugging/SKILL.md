---
name: advanced-debugging
description: Diagnose DualWave crashes, hangs, audio dropouts, device failures, native interop problems and resource leaks with repeatable evidence. Use when investigating an issue beyond a simple unit-test failure or tracing unmanaged/resource lifetime.
---

# Advanced Debugging

## Repeatable workflow

1. Reproduce with a minimal scenario and record OS/build, mode, endpoint class/IDs in redacted form, renderer strategy, sample rate, app version and exact steps.
2. Capture logs, counters and traces before changing code. Preserve timestamps and correlate capture gaps, renderer faults, reconnect state and UI actions.
3. Form a falsifiable root-cause hypothesis and identify the owning thread/resource. Use a dump for a crash/hang or heap-growth case; use counters/trace for CPU, GC, allocation or scheduling.
4. Change the smallest correct cause, then add a deterministic regression test or a documented hardware reproduction.
5. Re-run the original scenario and compare evidence. Record the result and remaining uncertainty; do not claim root cause is fixed solely because the symptom disappeared once.

## Tool selection

- `dotnet-counters`: live CPU, GC, heap and exception trend checks.
- `dotnet-trace`: managed/EventPipe CPU and runtime activity.
- `dotnet-dump`: collect/analyze managed dumps; inspect native state with WinDbg when needed.
- `dotnet-gcdump`: managed heap type counts and retention clues.
- Process Explorer: handles/modules/process state; Process Monitor: filtered file/registry/process activity.
- PerfView/WPR/WPA: ETW scheduling, allocation, audio or system-wide analysis when installed.

Treat dumps and traces as sensitive: store locally, avoid uploading them, redact paths/user/device identifiers before sharing, and remove them when no longer needed.

## Leak investigation

Compare repeated identical cycles (start/stop, device reconnect, window open/close). Distinguish reachable cached objects from true retention; inspect event subscriptions, timers, COM wrappers, native handles, threads and buffers. Fix ownership/unsubscription/disposal rather than forcing GC.

## References

- [.NET diagnostics overview](https://learn.microsoft.com/dotnet/core/diagnostics/tools-overview)
- [dotnet-dump](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-dump)
- [WinDbg](https://learn.microsoft.com/windows-hardware/drivers/debugger/)
