---
name: production-code-review
description: Review DualWave changes for correctness, real-time safety, recovery, privacy, compatibility and release readiness. Use when asked to review code, diffs, a pull request or production readiness.
---

# Production Code Review

## Review method

1. Read the request, `AGENTS.md`, relevant project skill and current diff. Check repository status and distinguish the proposed patch from pre-existing user changes.
2. Trace changed behavior through callers, settings, engine lifecycle, UI and installer where applicable. Prioritize concrete regressions over style preferences.
3. Check for audio deadline violations, thread races, device invalidation/recovery errors, changed latency accounting, DSP clipping/NaNs, UI thread blocking, data loss, privacy/network changes and install/uninstall hazards.
4. Verify relevant API assumptions against Microsoft Learn and Context7. Confirm tests cover important branches; do not state tests passed unless run.
5. Report findings first, ordered by severity, each with file/line, failure scenario and impact. Then note unanswered risks and verification limits. If no findings, say what was inspected and what was not run.

## DualWave release gate

- No accidental network/telemetry/driver installation.
- Laptop output survives Bluetooth failure and recovery.
- Default-device ownership is restored across normal exit, crash recovery and uninstall.
- Existing settings and Lite/Full mode behavior remain compatible or have explicit migration/tests.
- Hardware-specific claims are supported by the documented Windows verification procedure.
