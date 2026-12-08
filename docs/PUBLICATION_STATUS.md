# Publication status — 2026-12-08

## Scope

The public repository is a source preview of DualWave under its existing MIT
license. It starts with a snapshot of the current source. Previous local Git
history remains private and unchanged; no old author metadata is included.
The source application version remains 0.9.0-beta. No stable release is claimed.

## Binary distribution blockers

- The existing self-contained candidate bundles .NET and Windows Desktop 8.0.34.
  .NET 8 reached end of support on 2026-11-10. A supported runtime must be qualified.
- The applicable redistribution grant for Windows SDK projection DLLs must be
  verified before uploading a binary containing them.

Accordingly, no installer or portable executable is published. Reviewed CI templates
are stored in `.github/workflow-templates/`, inactive because the publishing credential
lacks GitHub's separate workflow permission. Local validation passed; hosted CI has
not run. The templates do not upload application packages. Source publication does not grant
additional redistribution rights to third-party dependencies.

## Verification limits

Historical engineering reports describe earlier local builds. Their test counts,
machine configuration and absence of a remote are dated evidence, not current
repository configuration. The previous local audit recorded 173 automated tests
passing, a clean Release build and formatting check, and no NuGet advisories.
The exported source snapshot passed `build/quality-check.ps1` on 2026-12-08:

| Check | Result |
| --- | --- |
| Restore, formatting and built-in analyzers | PASS |
| Clean Release build | PASS, zero warnings and errors |
| Automated tests | PASS, 146 Core and 27 Windows, none skipped |
| Direct/transitive NuGet advisory check | PASS, none reported by the configured NuGet source |
| Gitleaks 8.30.1 initial source scan | PASS, zero findings |
| Personal path/token pattern scan | PASS, no findings in candidate text files |
| Binary/cache/private artifact exclusion | PASS |
| Actionlint 1.7.12 | PASS |

The public preview tag is `v0.9.0-beta.1`; the application source metadata remains
`0.9.0-beta`. This release contains source only, not an installable application.

The final binary has not completed clean install/upgrade/uninstall, disconnected
playback, acoustic synchronization, extended hardware playback or sleep/wake tests.
Existing binaries are unsigned. These are disclosed limitations, not fabricated
passes. Incomplete noncritical hardware coverage alone does not prevent a future
beta once genuine binary distribution blockers are resolved.

Direct Windows playback leaves the secondary output owned by Windows, so effects
and delay apply to the mirrored output. Processing both outputs and microphone
synchronization require an independently installed compatible virtual cable.
No driver or proprietary audio decoder is distributed with the source snapshot.
