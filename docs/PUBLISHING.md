# Publishing DualWave updates

Use a clone of the public repository for future development. The original local
engineering history is private and must not be merged or pushed into this repository.

1. Create a branch, make a scoped change, update CHANGELOG.md and submit a pull request.
2. Run `./build/quality-check.ps1`; require GitHub build jobs to pass. Review the
   source and history for credentials, personal paths and unnecessary artifacts.
3. For binaries, first resolve every runtime, licensing, security and critical
   functionality blocker recorded in PUBLICATION_STATUS.md. Record hardware tests
   separately from simulated tests. Unsupported combinations remain untested.
4. Update the application version and prepare release notes with exact verification
   evidence and limitations. Use a beta version until stable gates pass.
5. Build with `./build/package.ps1 -OutputDirectory artifacts/release-VERSION`.
   Verify package contents, signatures, SBOM, installation/recovery behavior and
   SHA-256 hashes. Sign before generating final checksums if signing is available.
   The x64 outputs are `DualWave-Setup-x64.exe` and `DualWave-Portable-x64.zip`.
   Test the exact installer offline on clean Windows without a separately installed
   desktop runtime, including first start, upgrade and uninstall.
6. Commit source changes, push the reviewed branch and tag the tested commit.
   Never force-push or include private historical commits.
7. Create a GitHub Release for the tag. Upload the approved installer, portable ZIP,
   SHA256SUMS.txt and SBOM. Mark beta releases as prereleases, never as stable latest.
8. Download every asset without authentication and compare SHA-256 checksums.
   Update README download links only when those assets exist and have been verified.

Workflow templates are stored in `.github/workflow-templates/` because the initial
publishing credential lacks GitHub's `workflow` permission. After authorizing that
permission, move the YAML files into `.github/workflows/`, commit and push, and
verify their hosted runs. Until then, run the quality script locally.

The release.yml template deliberately validates source only. Add a packaging job
only after the binary gates are resolved and its artifact contents have been reviewed.

Source CI was activated through the authenticated GitHub integration and passed hosted run 48053048024. The release template remains inactive.
