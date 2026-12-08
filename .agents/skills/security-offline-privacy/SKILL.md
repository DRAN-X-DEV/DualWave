---
name: security-offline-privacy
description: Preserve DualWave's offline privacy and Windows security posture across code, dependencies, diagnostics, storage, permissions and release artifacts. Use when handling user data, adding packages, opening URLs, changing privileges or reviewing security-sensitive behavior.
---

# Security and Offline Privacy

## Non-negotiable product contract

DualWave has no network code, account, telemetry, automatic update, remote configuration, driver download or background upload. The user may explicitly open the release page in a browser. A feature request that changes this contract needs explicit product authorization before implementation.

## Review workflow

1. Trace data from capture/settings/device IDs/logs/diagnostics to disk, clipboard, process arguments or external applications. Minimize, redact and document retention.
2. Keep files within the documented per-user settings/log paths. Use atomic writes for crash-recovery state and protect recovery semantics against partial writes or stale data.
3. Avoid shelling out with user-controlled arguments, unsafe deserialization, broad registry edits, unnecessary administrator privileges and hidden persistence.
4. Inspect dependency provenance, license, maintenance and network behavior before adding packages. Do not add a dependency merely to simplify a small local operation.
5. Make permission prompts and elevated actions clear, optional where possible, and limited to the specific task. Never install a virtual audio driver automatically.
6. Ensure diagnostics are user-initiated, reviewed for usernames/device serials/paths and never transmitted automatically.

## References

- [Windows app security and deployment](https://learn.microsoft.com/windows/apps/package-and-deploy/)
- [MSIX package integrity enforcement](https://learn.microsoft.com/windows/msix/package/signing-package-overview#package-integrity-enforcement)
- Repository policy: `SECURITY.md`; product claims and data paths: `README.md`.
