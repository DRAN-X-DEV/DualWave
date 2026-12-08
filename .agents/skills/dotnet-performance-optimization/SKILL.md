---
name: dotnet-performance-optimization
description: Diagnose and improve .NET 8 performance in DualWave's engine, WPF app, tests and packaging pipeline. Use when changing managed concurrency, runtime behavior, startup, responsiveness or throughput.
---

# C# and .NET Performance Optimization

## Measurement-first workflow

1. Reproduce the issue and name a metric: CPU per core, callback/block duration, missed packets, allocation rate, GC pause, startup time, working set or UI latency.
2. Capture a baseline in Release on a representative Windows machine. Use `dotnet-counters` for first-level CPU/GC/runtime health and `dotnet-trace` or Visual Studio profiling to find hot stacks. Keep hardware and workload constant.
3. Change one cause at a time; repeat the same capture and compare the target metric plus audio correctness. Do not infer performance from code appearance.
4. Keep optimizations readable and bounded. Prefer eliminating repeated work and allocations on hot paths before unsafe code, pinning or custom pooling.

## DualWave-specific guidance

- Protect capture/render deadlines from GC and scheduler delays. Keep UI and filesystem work off audio threads.
- Reuse preallocated `Span<T>`/arrays for block processing; do not retain a span or pooled buffer beyond ownership.
- Treat `volatile`/`Interlocked` publication and immutable parameter snapshots as concurrency contracts. Do not add locks on the audio callback path without measuring and proving bounded behavior.
- Avoid busy loops when no capture packet is available. Use the existing event/wait/backoff model and verify idle CPU.
- Do not change global GC/PGO/project settings solely to address a local symptom. Benchmark startup, steady-state playback and reconnection separately.

## References

- [Overview of .NET diagnostic tools](https://learn.microsoft.com/dotnet/core/diagnostics/tools-overview)
- [dotnet-counters](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-counters)
- [dotnet-trace](https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-trace)
- Context7 `/dotnet/docs` was checked for .NET 8+ counters, allocation and trace workflows; when indexed docs lag, confirm exact commands on Microsoft Learn.
