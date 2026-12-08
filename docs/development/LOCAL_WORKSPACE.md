# Local workspace and installer

In the separated Windows workspace, `Source/` contains Git and `Downloads/`
contains the current verified installer and portable ZIP. The workspace launcher
passes the Downloads path to the source build entry point:

```cmd
Source\scripts\Build-Setup.cmd -DownloadDirectory "%CD%\Downloads" -ArchiveDirectory "C:\DualWave-Archive"
```

Without these options, the source entry point still writes to `dist/`.
Retain the most recent known-good candidate, unique QA evidence, and backups
outside the source tree. Review older stages using their hashes and test records
before removing duplicate packages. Keep interrupted stages until the failure
is understood.

## Install an existing package

Open `dist/DualWave-Setup-x64.exe` after a successful local build with
`Build-Setup.cmd`. The portable ZIP and SHA-256 checksums are alongside it.
The standalone installer does not require a separate .NET SDK or desktop
runtime on the target PC. Public binary release status is tracked in
[PUBLICATION_STATUS.md](../release/PUBLICATION_STATUS.md).

## Build a new local candidate

With the pinned SDK, PowerShell 7 and Inno Setup 6 already installed, run
`Build-Setup.cmd` from the repository root, or:

```powershell
./scripts/build/local-release.ps1 -NoOpen
```

A successful run verifies both package hashes, replaces the local `dist`
folder, and retains the previous folder and publish evidence in the sibling
`DualWave-Archive/local-builds/<run-id>/` directory. Keep that directory private.
The SBOM and notices are alongside the packages in `dist/`.
A failed build leaves the prior
`dist` untouched unless a filesystem failure also prevents rollback;
the stage remains available for recovery. No public release is created.
Keep the exact candidate and its evidence until the documented release gates pass.

## Clean reproducible build caches

Close the IDE and any active builds. Preview first:

```powershell
./scripts/build/clean-local.ps1
```

If the preview is correct, remove only ignored project bin/obj outputs:

```powershell
./scripts/build/clean-local.ps1 -Apply
```

The next build restores these outputs. Never use a blanket `git clean -fdx`.
The helper intentionally does not touch `artifacts`, `dist`, test evidence,
benchmark reports, private backups, settings, tracked source or Git history.

## Review legacy local artifacts separately

The old AuraLink installers, dated rebrand/reliability outputs, duplicate
portable archives and old publish directories may be obsolete. Identify the
exact candidate version and hashes; preserve any unique hardware, security,
licensing, installer verification or rollback evidence. Move uncertain material
outside the active project into an archive before considering deletion. Do not
delete a private backup just because it is ignored by Git.

The root contains source projects, solution/configuration, essential legal and
contributor documents, and the build entry point. The `artifacts` and `dist`
directories are ignored; GitHub Releases, rather than Git-tracked executable
files, are the distribution channel for approved packages.
