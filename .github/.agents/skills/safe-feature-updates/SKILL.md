---
name: safe-feature-updates
description: Plan and implement DualWave feature changes while preserving existing routing, user settings, device recovery, offline behavior and release compatibility. Use when adding or changing product features or making cross-layer refactors.
---

# Safe Future Feature Updates

## Before implementation

1. Inspect the working tree, current product behavior in `README.md`, relevant decisions in `docs/architecture/DECISIONS.md`, progress/traceability docs, and adjacent tests. Treat uncommitted changes as user-owned.
2. Write down the user-visible behavior, affected layers (Core, Windows, App, tests, packaging), compatibility constraints, failure modes and rollback path.
3. Identify invariants: offline operation; no automatic driver install; independent output recovery; stable endpoint IDs; per-user settings; saved-default restoration; honest Bluetooth/A/V limits.
4. Check whether the feature requires a package, permission, network access, schema change, persistent data or installer behavior. Use the focused security/packaging skill too.

## Implement in safe increments

- Keep policy in Core and OS integration in Windows/App. Use interfaces/fakes for hardware-dependent decisions.
- Add backward-compatible settings defaults and explicit migration only when required. Malformed/old settings should degrade safely with actionable diagnostics.
- Keep operations cancellable and lifecycle-owned. Define cleanup for partial initialization, shutdown, disconnect and retry exhaustion.
- Add focused tests for behavior and regression boundaries. Update docs that make user-facing promises or describe verification.
- Review the complete diff and run only the checks requested or necessary under the user's verification request. Never claim hardware validation based only on simulation.

## Completion notes

Summarize user-visible change, affected files, validation performed, and remaining hardware/environment limits. Do not include or overwrite unrelated working-tree edits.
