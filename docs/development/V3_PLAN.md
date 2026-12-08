# DualWave V3 — Public Release Plan

Baseline: tag `v2-working` (commit `66d683c`). This plan extends/replaces the V2 specs; where they conflict, V3 wins. Refactor in place — do not rewrite working code. Update docs/development/PROGRESS.md after each milestone.

## Reusable code (from V2, keep as-is unless a milestone says otherwise)

| Area | What exists | V3 status |
|------|-------------|-----------|
| Core engine | `WindowsAudioEngine`, `RoutingPlan`, `DelayLine`, `JitterFifo`, `VariableRateResampler`, drift controller | Reuse on Windows; reuse DSP/resampler/drift on Linux |
| DSP | `DspPreset`, presets (Cinema, Night, Bass, Standard, Voice, mirror), limiter, meters, master/per-speaker volume/mute/solo | Reuse; fix loudness/limiter/volume-once per Section 4 |
| Calibration | Two-burst microphone calibration, inter-speaker delta, `MeasuredLatencyMs` | Reuse as optional path; manual sync + clap test added |
| WPF app | Graphite-and-silver UI, setup wizard, speaker sheets, sync sheet, diagnostics, tray popover, screenshots at 100/150/200% Dark/Light | Reuse for Windows Phase 1 |
| Tray | Win32 `Shell_NotifyIcon`, popover window, close-to-tray, single-instance, autostart | Reuse Windows |
| Probe tool | `devices`, `all`, `route`, `calibrate`, `avlag`, writes `probe-report.json` | Reuse; extend diagnostics |
| Tests | 92/92 passing (73 Core, 19 Windows) | Reuse; add fake-endpoint tests |
| Packaging | Inno Setup 6 per-user installer, portable zip, self-contained single-file exe, silent install/uninstall verified | Reuse; add driver bundling + checksums + release workflow |

## Gaps to fill (per V3 spec)

| Section | Gap | Milestone |
|---------|-----|-----------|
| 2 | `ICaptureProvider` / `ICaptureMode` abstraction with three modes (Full bundled VB-CABLE, Lite loopback-on-default-Bluetooth, Not available) | P2 |
| 2 | Driver install page ("VB-CABLE by VB-Audio Software", donate link, THIRD_PARTY_NOTICES.md), silent install, reboot handling, uninstall restore + offer to remove device | P4 |
| 2 | `docs/security/VB_AUDIO_PERMISSION.md` checklist + ready-to-send email (OWNER TODO, gate before bundling) | P4 |
| 3 | Hardware-agnostic laptop detection (form factor, not "Realtek"), exclude BT/virtual/HDMI/USB unless nothing else, "Speaker A/B" wording | P3 |
| 3 | Manual Sync control + clap test helper; calibration optional when no mic | P3 |
| 3 | Sample-rate/format matrix tests (44.1/48/96/192 kHz, stereo/multichannel, int16/int24/float32) | P3 |
| 4 | Preset loudness within 1.5 dB of Standard; per-preset limiter ceilings applied; volume applied exactly once, master 100% = unity | P1 |
| 4 | Laptop high-pass ~180 Hz in non-mirror modes (test: below -30 dB under 120 Hz) | P1 |
| 4 | Underrun fix: larger render buffer / timer-driven fallback; target <1 underrun/min on Balanced | P1 |
| 4 | Idle CPU <3% of one core, window hidden; 2-hour soak, zero resyncs | P1 |
| 4 | Level-matched A/B button (Processed vs Bypass) | P1 |
| 5 | Copy-diagnostics button (Settings → Advanced + tray menu), clipboard text report, no personal data | P5 |
| 5 | `.github/ISSUE_TEMPLATE/bug_report.yml` | P5 |
| 5 | `docs/user-guide/COMPATIBILITY.md` seeded with owner's machine, rest "untested" | P5 |
| 5 | "Why is it silent?" button with one-click fixes | P5 |
| 6 | LICENSE (MIT), THIRD_PARTY_NOTICES.md, CHANGELOG.md, CONTRIBUTING.md, SECURITY.md, code of conduct | P6 |
| 6 | README rewrite for strangers (pitch, screenshot, download link, 3-step quick start, modes, limits, privacy, uninstall) | P6 |
| 6 | GitHub Actions: tag build → test → publish single-file + installer + zip + SHA256SUMS → Release; PR runs tests | P6 |
| 6 | docs/release/CODE_SIGNING.md (SignPath or similar), SmartScreen "More info → Run anyway" docs | P6 |
| 6 | Semantic Versioning, first public 0.9.0-beta, "Check for updates" opens Releases page only | P6 |
| 7 | Linux backend (PipeWire/PulseAudio via libpulse P/Invoke), null sink capture/restore, Bluetooth A2DP, Avalonia UI port | P7 |
| 7 | AppImage + .deb packaging, linux-x64/arm64 self-contained | P7 |
| 8 | docs/release/GATE_A.md owner test steps; wait for "GATE A PASSED" | P0/GATE A |
| 8 | Final honest report: three lists (Implemented and tested / Needs real-hardware check / Not done) | P8 |

## Milestones (execute in order)

| Milestone | Deliverable | Acceptance |
|-----------|-------------|------------|
| P0 | Tag v2-working, audit vs spec, write docs/development/V3_PLAN.md | Plan lists reusable code and gaps |
| P1 | Section 4 quality fixes, A/B button, 2-hour soak | Tests pass; audit numbers meet targets |
| P2 | ICaptureMode, Lite mode, mode selection, fake-endpoint tests | Lite mode runs with Bluetooth as default; tests pass |
| P3 | Hardware generalization, manual sync and clap test | Fake-hardware profile tests pass |
| P4 | Bundled driver install, uninstall, VB_AUDIO_PERMISSION.md, notices | Installer builds; owner TODO recorded |
| GATE A | docs/release/GATE_A.md, owner tests Full + Lite mode on real laptop | Owner confirms "GATE A PASSED" |
| P5 | Diagnostics button, issue template, COMPATIBILITY.md, "Why is it silent?" | Works and is tested |
| P6 | Release engineering: README, licenses, Actions workflow, checksums | Tagged build → Release with installer, zip, checksums |
| P7 | Linux backend + Avalonia UI, AppImage + .deb | Fake-backend tests pass; Linux test steps written |
| P8 | Final audit, honest three-list report | All tests green |

## Open owner decisions (do not block coding)

- Code signing provider for the Windows installer (docs/release/CODE_SIGNING.md lists options; unsigned is acceptable for beta with SmartScreen note).
- Written confirmation of VB-CAudio bundling terms before the first public release (docs/security/VB_AUDIO_PERMISSION.md).
- First public version: spec recommends 0.9.0-beta.
