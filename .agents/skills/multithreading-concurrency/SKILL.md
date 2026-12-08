---
name: multithreading-concurrency
description: Design safe concurrency in DualWave's capture, render, control, reconnect and WPF threads. Use when changing shared state, locks, cancellation, events, queues, timers, async code, thread priority or resource shutdown.
---

# Multithreading and Concurrency

## Ownership map first

Trace who creates, reads, publishes, stops and disposes each object. DualWave has time-sensitive capture/render paths, a separate supervisory control path and a WPF Dispatcher. Document the ownership and allowed cross-thread communication before adding synchronization.

## Safe change workflow

1. Define state ownership, publication boundary, lifetime and shutdown ordering.
2. Prefer immutable snapshots, `Interlocked`/`Volatile` publication, bounded single-producer/single-consumer queues, and message passing over shared mutable graphs.
3. Give every worker a cancellation path, bounded blocking/wait behavior, exception policy and deterministic join/dispose path.
4. Keep device/UI callbacks short; move slow work to an owned worker and marshal only UI updates through the Dispatcher.
5. Do not invoke external events while holding internal locks. Unsubscribe callbacks before disposing their targets.
6. Test races with deterministic fake schedulers/barriers where practical; test repeated start/stop, cancellation and device loss.

## Audio constraints

- No unbounded lock waits, synchronous UI dispatch, async-void work, file I/O, or device enumeration on an audio servicing thread.
- Keep each output isolated so one blocked or faulted renderer cannot stall the other path.
- Thread priority and MMCSS do not repair unbounded work. Use them only after measuring deadlines and keep control/UI work schedulable.
- Avoid racing `Dispose` with callback access; quiesce producers before freeing buffers and endpoints.

## References

- [MMCSS](https://learn.microsoft.com/windows/win32/procthread/multimedia-class-scheduler-service)
- [.NET threading diagnostics](https://learn.microsoft.com/dotnet/core/diagnostics/)
- [WPF threading model](https://learn.microsoft.com/dotnet/desktop/wpf/advanced/threading-model)
