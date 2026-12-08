# DualWave 0.9.0-beta

DualWave mirrors Windows audio to a laptop output and one Bluetooth speaker. This beta is
Lite-first and runs without a driver or administrator prompt in Lite mode.

## Modes

- **Lite (default):** Windows plays directly to the Bluetooth speaker. DualWave captures the
  Bluetooth loopback and renders a delayed copy to the laptop speakers. Lite, Standard,
  Cinema Surround and Voice Focus presets are available.
- **Full:** when VB-CABLE is already installed, DualWave can route captured audio to both
  outputs and enable the Full-mode processing and automatic microphone calibration. DualWave
  does not download, install, or bundle VB-CABLE.
- **Force Lite:** use Settings → Advanced → Force Lite mode or launch with `--force-lite`,
  including on systems where a virtual cable is installed.

## Known limits

- Automatic two-output sync calibration and the microphone A/V measurement are unavailable in
  Lite because the Bluetooth path is owned by Windows and DualWave's corresponding engine slot
  is silent. Adjust the laptop delay manually from the laptop speaker card.
- Bluetooth radio latency cannot be removed. Browser video cannot be shifted by DualWave.
- Surround processing is a stereo simulation, not Dolby/DTS decoding.
- The installer is unsigned. Windows SmartScreen may warn; choose **More info → Run anyway**.
- Listening quality, Lite hardware behavior, and device compatibility need owner/community
  checks. Automated tests and probes do not replace those checks.

## Distribution

The public beta artifacts are a self-contained portable ZIP and per-user installer.
The installer contains no audio driver. Review the manifest and SHA-256 checksums before publication.
