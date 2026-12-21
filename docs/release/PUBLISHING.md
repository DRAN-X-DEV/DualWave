# Publishing DualWave updates

Use a clone of the public repository for future development. The original local
engineering history is private and must not be merged or pushed into this repository.

1. Create a branch, make a scoped change, update this folder's `CHANGELOG.md` and submit a pull request.
2. Run `./scripts/build/quality-check.ps1`; require GitHub build jobs to pass. Review the
   source and history for credentials, personal paths and unnecessary artifacts.
3. For binaries, first resolve every runtime, licensing, security and critical
   functionality blocker recorded in PUBLICATION_STATUS.md. Record hardware tests
   separately from simulated tests. Unsupported combinations remain untested.
4. Update the application version and prepare release notes with exact verification
   evidence and limitations. Use a beta version until stable gates pass.
5. Build with `./scripts/build/package.ps1 -OutputDirectory artifacts/release-VERSION`.
   Verify package contents, signatures, SBOM, installation/recovery behavior and
   SHA-256 hashes. Sign before generating final checksums if signing is available.
   The x64 outputs are `DualWave-Setup-x64.exe` and `DualWave-Portable-x64.zip`.
   Test the exact installer offline on clean Windows without a separately installed
   desktop runtime, including first start, upgrade and uninstall.
6. Commit source changes, push the reviewed branch and tag the tested commit.
   Never force-push or include private historical commits.
7. Create a GitHub Release for the tag. Upload the approved installer, portable ZIP,
   SHA256SUMS.txt, DualWave.cdx.json, LICENSE.txt and THIRD_PARTY_NOTICES.md. Mark beta releases as prereleases, never as stable latest.
8. Download every asset without authentication and compare SHA-256 checksums.
   After approving and verifying the public assets, refresh the public release metadata
   with `node scripts/site/check-release.mjs --refresh vVERSION` (Node.js 22 or later).
   Use [the manifest](../release-manifest.json) to update versions, links and size
   labels in the README and website in the same pull request. Keep the listed
   release pinned to the verified public tag even when newer draft tags exist.
   Include experimental ARM64 links in both places only after verifying public
   ARM64 assets. Run `node scripts/site/check-release.mjs --online` to compare
   both pages and the manifest against the GitHub release API. CI uses its
   read-only repository token for API quota. The validator rejects drafts.

Source CI builds and tests on pushes and pull requests, with direct and
transitive vulnerability auditing on Windows. A version tag that matches the
application version starts the Windows packaging workflow. It tests the source
and verifies the package hashes, SBOM, and notices before uploading to Actions.
The workflow uses read-only repository permissions. A maintainer publishes the
exact previously tested files through GitHub Releases after the offline install
and physical playback gates pass. An Actions rebuild is evidence of buildability
and should be tested separately if it is selected for distribution.
