# Final pre-publication audit

This is the historical local binary-candidate audit. For the current public source
preview and repository configuration, see [publication status](../release/PUBLICATION_STATUS.md).
The NO-GO below applies to the installer/portable candidate, not source publication.

**Decision: NO-GO.** The Windows x64 candidate includes .NET and Windows Desktop
8.0.34. Microsoft ended .NET 8 support on 2026-11-10. A clean NuGet advisory
query does not establish that a self-contained runtime remains supported.
Qualify a supported runtime before the public beta.
[Microsoft .NET release status](https://github.com/dotnet/core/blob/main/release-notes/8.0/README.md)

## Security and repository safety

- Gitleaks 8.30.1 returned zero findings for reachable Git history and a copy
  of the nonignored candidate tree. A separate pattern scan found two historical
  profile paths and one distinct author email outside GitHub's noreply domain.
  No values are included here. The maintainer must review publishing the existing
  history and author metadata. History was left intact.
- Reviewed file replacement and recovery paths, per-user configuration, COM and
  P/Invoke declarations, single-instance signaling, installer hooks, and external
  links. First-party Win32 imports are now restricted to System32. This review did
  not perform adversarial loader tests or cover every native dependency's loader.
- Startup logs omit raw command-line arguments. Logs may still include device and
  exception detail. Settings and recovery state rely on Windows user-profile
  permissions. The named activation signal can bring the app forward and does not
  accept commands or audio. Local denial of service on shared sessions was not tested.
- Windows builds now use pinned GitHub Action commits and read-only permissions.
  Checkout leaves no persisted token. Packaging runs separately from the job with
  permission to create a draft. Actionlint 1.7.12 passed. Hosted runs, branch
  protection, tag protection, and private vulnerability reporting remain unverified.
- No origin is configured. No official GitHub URL can be confirmed here.

## Privacy

Code review found no application HTTP/telemetry service or audio uploads. The user
can open a vendor link, and Bluetooth service queries use Windows Bluetooth APIs.
Microphone calibration buffers audio in memory. Local settings store device IDs
and timing or EQ measurements. Local diagnostics, logs, and records are described
in [PRIVACY.md](../../PRIVACY.md). A disconnected full playback session and network
trace remain unverified.

## Licensing

The project already declares MIT. This audit did not change it. The previous
NAudio and FluentAssertions descriptions were corrected using exact package
metadata and upstream terms. FluentAssertions 8.8.0 is test tooling with
commercial-use restrictions. The Inno Setup compiler reported its non-commercial
edition, and the included license text and publisher terms should be reconciled
before commercial use.

Both distribution formats now carry the app license, Inter's OFL text, NAudio's
MIT text, Apache 2.0, the restored .NET license material and component notices.
The CycloneDX inventory describes the app payload. [Dependency inventory](DEPENDENCY_INVENTORY.json)
lists resolved project NuGet metadata, including test and benchmark packages.
The Windows SDK projection is governed by separate SDK terms linked in its
package. The exact redistribution grant for the bundled SDK DLLs still needs
confirmation against the applicable redist list. Installer engine and build tools
are described separately in [third-party notices](../../THIRD_PARTY_NOTICES.md).

No VB-CABLE installer, third-party audio driver, or Dolby decoder was identified in
the package manifest. Repository branding, screenshots, fonts, and DSP were reviewed
for obvious third-party provenance. Historical authorship and chain of title for
every image and algorithm were not independently verified.

## Release evidence

| Check | Status |
| --- | --- |
| Clean Release build and .NET analyzer/format checks | PASS, zero warnings or errors |
| Automated tests | PASS, 146 Core and 27 Windows |
| NuGet direct and transitive advisory query | PASS, solution and separate benchmark project reported zero advisories |
| Portable ZIP and installer compilation | PASS |
| SHA-256 | PASS, matched generated manifest. All extracted portable files matched staged hashes |
| Extracted executable launch | PASS, tray smoke exited with code 0 |
| Artifact metadata | DualWave 0.9.0-beta, base commit 3fa739d8228dd893606bc175778b21c330336eec plus working tree changes. Setup file version 0.9.0.0 |
| Code signing | Both app and installer are unsigned |
| Fresh install, upgrade, uninstall and crash recovery | NOT RUN. Local profile already has DualWave installed and there was no disposable profile available |
| Physical playback and listening | NOT RUN on final build. Earlier Realtek/Croma results are historical, and hardware beta Test 01 has no operator result |
| Antivirus false positive | No specific detection was supplied. No protection settings were modified |

## Before publication

1. Move the release build to a supported .NET runtime and repeat the clean gate.
2. Resolve the SDK distribution terms and review Git metadata and historical profile paths.
3. Verify the destination GitHub repository and enable private vulnerability reporting.
4. Complete offline playback, physical hardware, clean install, upgrade, uninstall
   and default-recovery gates. Use an isolated Windows profile for installer tests.
5. Decide whether to sign. Recompute and verify published checksums after signing
   or rebuilding. Review the draft and request explicit publication approval.
