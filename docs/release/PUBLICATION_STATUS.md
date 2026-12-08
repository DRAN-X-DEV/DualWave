# Publication status

The public GitHub release is the **v0.9.0-beta.1 source preview**. Windows binary candidates remain unpublished. Windows 11 x64 is the qualification target. The release branch uses the SDK pinned in `global.json` and app-local .NET and Windows Desktop 10.0.15.

| Candidate | Evidence |
| --- | --- |
| beta.5 | The GitHub draft records source commit `35437598b4d882b7cbd7ef77983903f49d6f17fe`. All six downloaded-file SHA-256 values match the draft asset digests. The user reported playback working on Realtek + Croma, without a complete timing or fault-recovery record. |
| beta.6 | Contains capture invalidation recovery and deferred resource disposal. Candidate-specific CI, package and deployment results must be tied to the source SHA and asset hashes before publication. |
| Previous candidates | Reports of echo, distortion and dropouts on beta.2 are historical failures. Earlier render and resampling changes address plausible contributors. Current acoustic behavior requires listening and measurement. |

The installer and portable ZIP include the .NET Desktop Runtime. There is no bundled audio driver. Microsoft allows redistribution of the unmodified Windows SDK projection DLLs used for Bluetooth status and reconnect assistance. Packaging verifies both DLLs against the restored package. See the [SDK redistribution list](https://learn.microsoft.com/en-us/legal/windows-sdk/redist#microsoftwindowssdknetref) and [third-party notices](../security/THIRD_PARTY_NOTICES.md).

## Required evidence before publication

- Confirm clean offline Windows 11 x64 installation and startup as a standard user with no separately installed desktop runtime. Confirm portable startup, upgrade and uninstall. Verify rollback and Windows default restoration.
- On the exact candidate, confirm that Realtek + Croma plays cleanly in both supported routing modes where available. Measure acoustic skew, check independent levels and test reconnect, format changes, sleep, default switching, abnormal exit and at least one hour of playback.
- Record startup, CPU, private working set and resource trends on a representative playback system. Record the exact installer and ZIP hashes, SBOM, license notices, signing state and supported device combinations.

The [test procedure](VERIFY_ON_WINDOWS.md) records expected behavior. The beta remains a prerelease and requires physical compatibility and stability evidence before a stable release.

## Candidate evidence — December 9, 2026

The beta.6 draft matches source commit `89cd8b1eb7e164aadc692009e633549ae85ebdd7`. All 181 automated tests passed, including two new Windows regressions. The Release build reported zero warnings and errors. Formatting, NuGet advisory checks, Gitleaks, Actionlint and CycloneDX 1.5 schema validation passed. [Hosted Windows and Linux CI](https://github.com/DRAN-X-DEV/DualWave/actions/runs/48132995328) and [hosted Windows packaging](https://github.com/DRAN-X-DEV/DualWave/actions/runs/48133069528) passed.

The installer is 56,840,031 bytes and the portable ZIP is 83,918,751 bytes. Their SHA-256 values and the four supporting files match the staged GitHub draft. The setup and DualWave app are unsigned. Physical playback, acoustic timing and the isolated deployment lifecycle remain required before publication.
