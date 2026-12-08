# Publication status — 2026-12-08

## Realtek + Croma audio retest required

The installed beta.2 candidate passed two-output playback, independent volume,
stable timing and restoration of Windows defaults. The listener reported echo,
distortion and dropouts. These are unresolved release blockers.

The beta.3 test build removes the Home action buttons, avoids scheduling a render
worker for the Windows-owned output, sizes the resampler's output for the negotiated
rate, corrects its passband, and reports capture discontinuities, render underruns
and dropped frames separately. For native Bluetooth it subtracts expected mirror
buffering before adding software delay. That estimate cannot measure Bluetooth
transport or acoustic skew. Use Settings to choose the two outputs and place the
slower endpoint in the secondary slot in direct playback mode. Use the primary
speaker's manual delay adjustment if the estimate is off.

Repeat listening on Realtek + Croma with the same material and volume, first with
automatic alignment and then with manual delay if needed. Copy redacted diagnostics
after any glitch. Record both device profiles, audible echo, clipping, dropouts,
volume response, reconnect behavior, and restoration of defaults on exit. Confirm
the exact build separately with offline installation and uninstall in the Windows VM.

## Standalone binary candidate

The beta.2 packaging branch pins the .NET SDK to 10.0.404 and the .NET and
Windows Desktop runtime to 10.0.15. The installer packages the self-contained
publish directory so the runtime loads from the application directory.

Microsoft's [Windows SDK redistribution list](https://learn.microsoft.com/en-us/legal/windows-sdk/redist#microsoftwindowssdknetref)
explicitly grants redistribution of the listed unmodified
`Microsoft.Windows.SDK.NET.Ref` files to enable WinRT calls. DualWave uses WinRT for
Bluetooth device status, battery reporting and reconnect assistance. Packaging
checks the two published DLLs against the restored package and rejects developer
metadata and drivers. Clean offline install and critical functionality verification
are required before uploading the candidate.

The local candidate resolved `Microsoft.Windows.SDK.NET.Ref` 10.0.19041.57 from
NuGet. Both published DLLs matched the files under the package's `lib/net8.0`
byte for byte. That directory name describes the projection package layout.
The application's runtime configuration includes only .NET and Windows Desktop
10.0.15. The Windows Desktop pack includes `vcruntime140_cor3.dll`.

| Local candidate check | Result |
| --- | --- |
| Release build and formatting | Passed, zero build warnings and errors |
| Automated tests | 146 Core and 27 Windows passed |
| Published WPF gallery startup and exit | Passed on the development PC with a nonexistent `DOTNET_ROOT` |
| x64 installer compilation | Passed, unsigned, 56,842,453 bytes |
| Portable archive | 83,918,205 bytes |
| Uncompressed application payload | 207,632,268 bytes before installer bookkeeping |
| Clean offline install, upgrade, exit recovery and uninstall | Pending an isolated Windows test machine |
| Physical dual-output playback and synchronization | Not tested on this candidate |

The installer is about 37% smaller than the previous 90,199,041-byte local
candidate. Application-local files avoid nested single-file compression.
Target current supported Windows 11 releases on x64. Other Windows versions
need deployment testing before they can be advertised as supported for DualWave.

## Historical source preview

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

Accordingly, no installer or portable executable is published. Source-only CI is active
in `.github/workflows/build.yml`. Hosted run 48053048024 passed on Windows and Linux.
It does not upload application packages. Source publication does not grant
additional redistribution rights to third-party dependencies.

## Verification limits

Historical engineering reports describe earlier local builds. Their test counts,
machine configuration and absence of a remote are dated evidence, not current
repository configuration. The previous local audit recorded 173 automated tests
passing, a clean Release build and formatting check, and no NuGet advisories.
The exported source snapshot passed `scripts/build/quality-check.ps1` on 2026-12-08:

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
