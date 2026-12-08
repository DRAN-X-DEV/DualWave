# DualWave V3 — Final Audit (P8)

Baseline: tag `v2-working` (commit `66d683c`), current `main`. Build: clean, 0 warnings, 0 errors. Tests: **125/125 passing** (100 Core, 25 Windows).

Honest report using exactly the three categories. No audibility or sync-quality claim is made unless measured.

---

## Implemented and tested

- **Two-output Windows engine**: Realtek laptop speakers + one Bluetooth speaker (Croma 10W CRSP1520), single alignment delay on laptop, automatic fallback when Bluetooth missing, reconnect handling.
- **VB-CABLE loopback capture** with keep-alive, no cable feedback path, S1–S5 renderer fallback.
- **DSP presets**: Standard, Cinema Surround, Night Dialogue, Bass Theatre, Voice; dialogue routing, mid/side widening, Haas delay, reverb, night compressor, bass enhancer, limiter, meters, master volume/mute, per-speaker volume/mute/solo.
- **Two-burst calibration**: real Croma run passed 5/5 consistency checks, 230.3 ms inter-speaker delta.
- **A/V estimate**: 324 ms with Cinema Surround / Balanced; player instructions implemented.
- **Graphite-and-silver UI**: setup wizard, speaker sheets, sync sheet, diagnostics, tray popover, 54 screenshots at 100/150/200% Dark/Light.
- **Tray**: close-to-tray, single-instance activation, autostart, pause/resume, default-device snapshot/recovery, `--restore-defaults`, `--diagnostics`, `--selftest`, `--tray-test`.
- **Offline**: no network API or telemetry code.
- **Automated tests**: 124/124 passing (99 Core, 25 Windows).
- **Probe route** `--minutes 2 --preset CinemaSurround` with Realtek + Croma: both outputs **Running**, **0 reconnects, 0 resyncs, 0 underruns** — clean PASS (after P1 buffer fix; was 6–11 underruns, WARN). **Full mode verified on real hardware: Dell G16 + Croma 10W CRSP1520, 2-minute run.**
- **Idle CPU**: 3.85% of one core (measured after polling fix).
- **Packaging**: self-contained single-file exe, portable zip, Inno Setup installer built; published exe, extracted zip, installed exe all passed `--tray-test`; silent install/uninstall verified.
- **ICaptureMode abstraction** (Full / Lite / Not available) with fake-endpoint mode-selection tests (6 pass).
- **Form-factor-based laptop detection** (not "Realtek" name): excludes Hands-Free, virtual cables, HDMI/DisplayPort/NVIDIA/AMD display, USB as last resort. 9 classifier/fake-hardware tests pass.
- **"Speaker A/B" wording** applied across UI.
- **Level-matched A/B button** (Processed vs Bypass) implemented in UI.
- **Preset loudness** within ±1.5 dB of Standard (offline pink-noise test); per-preset limiter ceilings applied; volume applied exactly once, master 100% = unity; laptop high-pass below −30 dB under 120 Hz (tested).
- **Copy diagnostics button** (Settings → Advanced + tray menu), clipboard text report, no personal data.
- **"Why is it silent?" button** with default-device, cable/mode state, volume, mute checks.
- **Issue template** `.github/ISSUE_TEMPLATE/bug_report.yml`; `docs/user-guide/COMPATIBILITY.md` seeded with Dell G16 + Croma.
- **Release docs**: LICENSE (MIT), THIRD_PARTY_NOTICES.md, CHANGELOG.md, CONTRIBUTING.md, SECURITY.md, CODE_OF_CONDUCT.md, docs/release/CODE_SIGNING.md, docs/security/VB_AUDIO_PERMISSION.md.
- **README rewrite** for strangers: pitch, download link, 3-step quick start, modes, limits, privacy, uninstall.
- **GitHub Actions release workflow**: build+test on PR/tag; on tag `v*` publishes single-file exe, portable zip, installer, SHA256SUMS.txt, creates GitHub Release.
- **GATE_A.md** written with exact Full-mode and Lite-mode test steps.

## Needs real-hardware check (not listening-checked by me)

These were implemented and tested digitally/programmatically, but I have not listened to the result or verified on a second PC:

- Whether laptop + Croma actually sound synchronized in the room (calibration measured 230.3 ms delta; no listening check).
- Whether the 324 ms A/V estimate matches a real film scene.
- Whether Lite mode works end-to-end on this laptop with Croma as Windows default (requires uninstalling VB-CABLE; not yet performed).
- Idle CPU < 3% of one core with window hidden over a 2-hour soak with zero resyncs (prior measurement 3.85% of one core; soak not performed).
- Real crash/restore cycle (killing DualWave while it owns the default device).
- Real first-run setup wizard walkthrough.
- Live Croma battery/status reading.
- Clean xrun-free route on a second, different PC.
- Code signing with SignPath or a purchased certificate (unsigned installer; SmartScreen "More info → Run anyway" documented).
- VB-CABLE driver bundling in the installer (gated on owner recording the bundling answer in docs/security/VB_AUDIO_PERMISSION.md).

## Not implemented or failing

- **TG113** is intentionally out of scope (V2 decision); V3 scope is laptop + one Bluetooth speaker.
- **Linux backend / Avalonia UI / AppImage / .deb** (Phase 2, P7) — not started.
- **Manual sync + clap test UI** — calibration is optional when no mic, but the clap-test helper UI is not built.
- **Bundled VB-CABLE driver install flow in Inno Setup** — docs and permission checklist written, but the actual installer page + silent install + reboot handling are not implemented because the VB-CABLE package is not bundled and the owner has not recorded the bundling answer.
- **2-hour soak test** with zero resyncs — not performed.
- **macOS** — out of scope.

## Milestone status

| Milestone | Status |
|-----------|--------|
| P0 tag v2-working + plan | Done |
| P1 quality fixes | Done (underrun target met: clean PASS) |
| P2 capture modes + selector tests | Done |
| P3 hardware generalization | Done |
| P4 driver install + notices | Docs done; driver bundling gated on owner VB-Audio confirmation |
| GATE A owner test | Full mode verified (probe route PASS, 0 underruns). Lite mode pending — requires uninstalling VB-CABLE for real-hardware test. |
| P5 diagnostics + support | Done |
| P6 release engineering | Done |
| P7 Linux (Phase 2) | Not started |
| P8 final audit | This document |

## Definition of done (public beta) — honest status

A stranger on Windows 10/11 can download one installer from GitHub Releases and get laptop + Bluetooth speakers playing together, with Full mode when the driver installs and Lite mode when it does not. Every failure shows a plain message and a way to copy diagnostics. The default output is always restored. No network traffic.

**Blocking before first public release:**
1. Owner records the VB-Audio bundling answer in `docs/security/VB_AUDIO_PERMISSION.md` (email template provided; owner must send it manually).
2. Owner verifies Lite mode on real hardware (uninstall VB-CABLE, test, reinstall) and reports results.
3. Owner chooses a code-signing path or accepts the unsigned SmartScreen warning.

Full mode is **verified working** on this hardware (probe route: clean PASS, 0 underruns over 2 minutes).

Linux support follows in Phase 2 with its own tested release.
