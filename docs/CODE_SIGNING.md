# Code signing — Windows installer

DualWave's installer is unsigned by default. Windows SmartScreen shows
"More info → Run anyway" for unsigned installers, which is acceptable for a
public beta but should be replaced with a real certificate before a 1.0 release.

## Recommended free path: SignPath Foundation

The SignPath Foundation (https://signpath.io) offers free code signing for
open-source projects. General steps (verify current eligibility on their site):

1. Publish the DualWave source to a public GitHub repository.
2. Sign up the repository with SignPath and connect the GitHub Actions workflow.
3. Add a signing step to the release workflow that uploads `DualWave-Setup.exe`
   to SignPath and downloads the signed file.
4. Attach the signed installer to the GitHub Release.

SignPath typically requires:
- A public repository with an OSI-approved license (MIT qualifies).
- A maintainer with a verified identity (GitHub account / email).
- Builds triggered from protected branches or tags.

## Where to plug it into the workflow

In `.github/workflows/release.yml`, after the Inno Setup compiler produces
`artifacts/DualWave-Setup.exe`:

1. Sign the exe with SignPath CLI (or via the SignPath GitHub App).
2. Output `artifacts/DualWave-Setup-signed.exe`.
3. Rename it back to `DualWave-Setup.exe` before attaching to the Release.
4. Generate SHA256SUMS.txt over the signed file.

Until signing is configured, the workflow attaches the unsigned installer and
the README documents "More info → Run anyway".

## Alternative: purchase a certificate

If the owner prefers, a standard code-signing certificate (DigiCert, Sectigo,
etc.) can be purchased and used with `signtool.exe` in the release workflow.
This costs money and is not required for the 0.9.0-beta.
