---
name: windows-installer-packaging
description: Build and maintain DualWave's Windows release pipeline, self-contained publish, portable ZIP, Inno Setup installer, signing and uninstall/recovery behavior. Use when changing packaging, release workflows, installation paths or upgrade/uninstall actions.
---

# Windows Installer and Packaging

## Current release shape

The project publishes a self-contained single-file Windows app, portable ZIP and per-user Inno Setup installer from `build/package.ps1` and `installer/dualwave.iss`. CI/release workflows live under `.github/workflows/`. Read current files before assuming output names, publish RID, shortcuts or install paths; preserve the existing distribution contract unless asked to change it.

## Change workflow

1. Trace clean install, upgrade, repair/reinstall, portable use, uninstall, interrupted install and rollback.
2. Keep per-user installation unprivileged by default. Any elevation must map to a clearly explained optional action; DualWave must never bundle/install the virtual cable.
3. Preserve settings and user data on upgrades. Ensure uninstall restores saved Windows default audio devices even after a crash or failed previous run, and does not remove unrelated driver/data.
4. Verify published files, runtime inclusion, architecture, version metadata, shortcuts, icon, uninstall registration and archive contents.
5. For signing changes, protect certificate material in CI secrets or a signing service, timestamp appropriately, and verify signatures on the final artifacts. Never commit signing keys/passwords.
6. Validate package scripts on a clean build output and review the exact artifact manifest. Do not claim the unsigned installer is trusted or SmartScreen-free.

## References

- [Windows packaging overview](https://learn.microsoft.com/windows/apps/package-and-deploy/packaging/)
- [MSIX package signing overview](https://learn.microsoft.com/windows/msix/package/signing-package-overview)
- [Sign an app package using SignTool](https://learn.microsoft.com/windows/msix/package/sign-app-package-using-signtool)
- Current DualWave packaging: `build/package.ps1`, `installer/dualwave.iss`, `.github/workflows/`.
