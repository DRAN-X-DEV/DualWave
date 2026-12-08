---
name: code-quality-audit
description: Audit DualWave changes for correctness, dead/unreachable code, duplication, complexity, analyzer findings and safe simplification. Use when asked to clean up, simplify, audit quality, remove unused code or inspect diagnostics.
---

# Code Quality Audit

## Audit workflow

1. Review the requested diff and repository state. Separate existing user edits from the patch under review.
2. Run relevant built-in Roslyn/.NET analyzer and formatting diagnostics; inspect severity, source locations and configuration. Treat warnings-as-errors as part of the contract.
3. Trace candidate unused code through callers, public API, reflection, XAML bindings/resources, serialization, P/Invoke, generated code, event handlers and plugin/runtime discovery before removal.
4. Find duplication by behavior and invariants, not text similarity alone. Extract shared code only when ownership, lifetime and semantics truly match.
5. Simplify incrementally without changing observable behavior. Preserve settings, routing order, audio timing, error recovery and accessibility.
6. Add regression tests for behavior that might change; run formatting, Release build and relevant tests.

## Reporting findings

Report concrete correctness/maintenance risks before style. Include file/line, scenario, impact and evidence. Classify tool warnings separately from proven defects and include justified false positives.

## Safe deletion rules

- Never delete code solely because static analysis marks it unused.
- Check WPF resource keys and XAML name bindings, reflection/attributes, JSON shape, native entry points, COM callbacks, test discovery, public API and command-line entry points.
- Remove one cohesive item at a time; inspect generated assets, installer payload and release diff after cleanup.
- Do not use mass-fix or cleanup commands against the whole repository without reviewing the exact diff.

## Validation

Use `dotnet format DualWave.sln --verify-no-changes --no-restore` and `scripts/build/quality-check.ps1`. Roslyn warnings are useful evidence but are not proof that runtime-discovered code is dead.

For production review, trace changed behavior through callers, settings, engine lifecycle, UI and installer. Prioritize audio deadlines, races, endpoint recovery, latency accounting, DSP clipping/NaNs, UI blocking, privacy/network changes and install/uninstall hazards. Confirm API assumptions against Microsoft Learn/Context7, and state what was not tested.
