# DualWave 0.9.0-beta.6

Public beta for Windows 11 x64. Both packages include the application and desktop runtime. Use the per-user installer, or extract the entire portable ZIP and open `DualWave.exe`. The candidate is unsigned and SmartScreen or organization policy may warn or block execution.

This candidate stops reading a capture stream invalidated by Windows and schedules a rebuild through the existing controller. Shutdown now defers releasing resources still in use by a stalled audio worker. An upgrade retains legacy files until the new payload has installed.

Direct playback sends the secondary output through Windows and mirrors audio to the primary. Delay and effects apply to the mirror. A compatible virtual cable already installed on the PC enables processing and microphone calibration for both paths. DualWave ships without a driver. Bluetooth timing and usable volume depend on the device and its Windows audio profile.

The beta was published on 2026-12-08 UTC. The release notes record successful automated and packaging checks and operator-confirmed offline install, two-output playback and default restoration. Full deployment lifecycle and detailed acoustic qualification remain outstanding before a stable release. See [publication status](PUBLICATION_STATUS.md) and the [verification checklist](VERIFY_ON_WINDOWS.md).
