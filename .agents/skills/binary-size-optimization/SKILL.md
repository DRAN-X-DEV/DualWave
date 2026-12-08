---
name: binary-size-optimization
description: Measure and reduce DualWave executable, publish, ZIP and installer size without breaking self-contained deployment, compatibility or audio behavior. Use when analyzing release footprint, resources, dependencies or publish options.
---

# Binary Size Optimization

## Measurement first

1. Preserve existing release artifacts; publish to a fresh temporary or uniquely named output directory.
2. Record source revision, SDK, RID, configuration and publish properties. Compare self-contained single-file, framework-dependent and portable forms only when the runtime installation requirement remains explicit.
3. Measure the executable, every publish file, compressed archive, installer and installed footprint separately. Identify the largest files and managed/native dependencies.
4. Attribute size changes to runtime, ReadyToRun, compression, resources, native dependencies, symbols or installer compression. Keep a manifest for before/after.
5. Validate launch, device discovery, settings, calibration and uninstall/recovery after any publish change.

## Safety

- Do not enable trimming or Native AOT blindly. Check reflection, WPF, XAML resources, NAudio/native interop and serialization roots; run compatibility tests and hardware checks.
- Do not use executable compression/obfuscation as a default size fix; test startup, antivirus reputation and crash diagnosability.
- Never remove fonts/icons/audio resources without checking theme, DPI, localization and installer use.
- Keep build tools, coverage collectors, analyzers and benchmarks out of the app project graph and final installer.
- Accept a size increase when it preserves reliability, audio quality, security or the no-manual-runtime-download requirement.

## References

- [Single-file deployment](https://learn.microsoft.com/dotnet/core/deploying/single-file/overview)
- [Trimming options and compatibility](https://learn.microsoft.com/dotnet/core/deploying/trimming/trimming-options)
- DualWave artifact script: `build/package.ps1` (inspect before running; it replaces files in `artifacts/`).
