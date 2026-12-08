---
name: release-quality-gate
description: Run DualWave's pre-release engineering gate for build, tests, formatting, dependency/security, offline behavior, performance, hardware and package contents. Use before production releases or when asked whether a change is release-ready.
---

# Release Quality Gate

## Required gates

1. Inspect `git status` and exact release diff; preserve unrelated user changes.
2. Run `scripts/build/quality-check.ps1` and resolve or document build, analyzer, formatting, test and vulnerability results.
3. Build and package Release artifacts into a clean output. Compare executable, ZIP, installer and installed sizes with `docs/development/PERFORMANCE_BASELINE.md`; verify developer and test dependencies are absent.
4. Install/uninstall test in a disposable Windows profile or VM. Verify per-user scope, shortcuts, upgrades, settings retention and default-device recovery.
5. Verify offline start and operation with network disconnected; check no telemetry, account, ad, updater or driver-download path was added.
6. Complete physical hardware checks in `docs/release/VERIFY_ON_WINDOWS.md`: both outputs, sync/drift, Bluetooth reconnect, dropouts, idle/active CPU and listening. Simulation is not a hardware pass.
7. Review accessibility, security/privacy, dependency licenses/advisories and final code diff.

## Evidence table

For every gate record `PASS`, `FAIL` or `NOT RUN`, plus command/device, date and concise evidence. Do not convert unavailable hardware or admin-dependent checks to pass. Compare performance and sizes against the same workload/build configuration.

## References

- `docs/development/CODE_QUALITY.md`
- `docs/development/PERFORMANCE_BASELINE.md`
- `docs/release/VERIFY_ON_WINDOWS.md`
- `scripts/build/quality-check.ps1`

## Installer and package changes

- Trace clean install, upgrade, reinstall, portable use, uninstall, interruption and rollback. Preserve per-user settings, recovery state and saved Windows defaults. Keep installation unprivileged and never bundle the virtual cable.
- Verify architecture, runtime inclusion, version metadata, shortcuts, icons, archive contents and manifests. Protect signing keys and verify final signatures; never claim an unsigned setup is trusted.
- Compare executable, publish directory, ZIP, installer and installed footprint. Keep tests, benchmarks, analyzers and tooling out of the shipped graph.
