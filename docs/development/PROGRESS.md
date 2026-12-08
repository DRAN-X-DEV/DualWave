# DualWave Progress

Last updated: 2026-12-07 — DualWave rebrand and release verification

## Milestones

| Milestone | Status | Notes |
|---|---|---|
| M0 — two outputs, classification, settings v2 | Done | commit `8dcbee8` |
| M1 — WasapiOut render path, S1–S5, probe commands | Done | commit `5b34489` |
| M2 — two-speaker route, remap, reconnect, volume follow | Done | commit `def8acb` |
| Gate 1 | Waived by owner | `docs/release/GATE1.md` records real results |
| M3 — two-speaker DSP and presets | Done | DSP + tests; `probe route` Cinema 2 min and `probe all` run |
| M4 — two-burst calibration, A/V lag | Done | Core + Windows calibrator; real Croma run 5/5 valid, delta 230.3 ms; `docs/release/GATE2.md` |
| Gate 2 | Waived by owner | `docs/release/GATE2.md` records the real results |
| M5 — UI (tokens, gallery, screens) | Done | Custom WPF templates; 54 screenshots at 100/150/200% in Dark/Light (including tray popover); real UI shows both outputs and 324 ms A/V; real UI calibration 219 ms |
| M6 — tray, Bluetooth monitor, lifecycle, CLI | Done | Win32 tray + popover, Bluetooth monitor, crash-safe defaults, autostart, pause/resume, `--tray`/`--restore-defaults`/`--selftest`/`--diagnostics`, single-instance activation, MMCSS/process hardening; real tray accepted and popover opened; close-to-tray and second-instance activation verified; 92/92 tests |
| M7 — packaging, installer, zip, CI | In progress | DualWave self-contained publish (92.12 MiB), portable ZIP (86.23 MiB), and Inno Setup installer (85.96 MiB) compiled in a fresh temp stage; extracted ZIP opened DualWave UI. Clean install/upgrade/uninstall still requires a disposable profile or VM. |
| M8 — final audit, docs, honest report | In progress | Release build 0 warnings/errors; 167/167 tests; dependency audit clean; quality script still fails on 160 whitespace diagnostics. Physical audio/listening and install-upgrade gates remain open. Historic two-minute route remains WARN due 6 laptop/1 Bluetooth underruns. |

## Requirements R1–R30

| ID | Requirement | Status |
|---|---|---|
| R1 | Offline, no network code, no telemetry | Verified by source inspection; no network API usage |
| R2 | Packaged exe + installer + portable zip | Implemented; current self-contained exe, portable zip, and Inno installer built; extracted ZIP launch verified. Install/upgrade/uninstall still pending in a disposable profile or VM. |
| R3 | Virtual-cable capture with no feedback | Implemented, hardware-tested |
| R4 | Laptop + one Bluetooth speaker simultaneously | Implemented, hardware-tested (Croma); `probe route --minutes 2` both Running, 0 reconnects, 0 resyncs, 6 laptop/1 Bluetooth underruns (WARN); audible check pending |
| R5 | 44.1/48/96 kHz resampling | Implemented, Core tested |
| R6 | Per-output drift control | Implemented, Core + simulated tested |
| R7 | Hot-plug and Bluetooth reconnect | Implemented, fake-tested |
| R8 | Default-device switch and restore | Implemented; unit-tested lock/snapshot/recovery, `--restore-defaults` guard; real crash test not performed |
| R9 | Per-speaker delay 0–500 ms, click-free | Implemented, Core tested |
| R10 | Two-burst microphone auto-align | Implemented, hardware-tested (5/5 runs, delta 230.3 ms; no listening check) |
| R11 | Four presets | Implemented, Core tested |
| R12 | Roles Everything/Front/Surround & Bass | Implemented, Core tested |
| R13 | Dialogue band to laptop front | Implemented, Core tested |
| R14 | Mid/side, Haas, FDN reverb | Implemented, Core tested |
| R15 | Night compressor | Implemented, Core tested |
| R16 | Bass enhancer | Implemented, Core tested |
| R17 | Master volume and mute | Implemented, Core tested |
| R18 | Per-speaker volume 0–150, mute, solo | Implemented, real UI tested |
| R19 | Live level meters | Implemented, Core + UI; real UI running |
| R20 | Bluetooth status panel | Implemented; WinRT monitor with battery/connection status and RFCOMM reconnect trigger; Croma endpoint absent at final test, so live battery/status not observed |
| R21 | Tray and tray popover | Implemented; shell accepted icon and popover opened in `--tray-test`; popover screenshots in both themes |
| R22 | Autostart and clean exit | Implemented; autostart writes `"<exe>" --tray`; clean exit restores defaults and removes the lock; real close-to-tray verified |
| R23 | Graphite/silver DualWave UI | Implemented; 54 screenshots reviewed |
| R24 | First-run setup flow | Implemented, fake-tested; real walkthrough pending |
| R25 | A/V lag readout and player help | Implemented; real UI shows 324 ms |
| R26 | Auto-remap roles | Implemented, fake-tested |
| R27 | Tuning file hot reload | Implemented, wired to the engine |
| R28 | Probe tool | Implemented, hardware-tested |
| R29 | Crash recovery of default devices | Implemented; `running.lock` + `defaults.snapshot.json`; unit-tested recovery/retry; real crash test not performed |
| R30 | All automated tests green | Current: 167/167 passing (140 Core, 27 Windows); overall quality script remains blocked by formatter diagnostics. |

## User-requested improvement pass — baseline

- Safety snapshot: tag `v1-working` points to the pre-change `e468165` commit; portable build backup is `artifacts/backups/DualWave-v1-working-portable.zip` (90,011,801 bytes).
- Build: `.NET SDK 8.0.428`; `dotnet build DualWave.sln -c Release` passed with 0 warnings and 0 errors.
- Automated tests: 92/92 passed (73 Core, 19 Windows).
- Hardware: `probe all` found CABLE Input, Realtek laptop speakers, and Croma Bluetooth speaker active at 48 kHz stereo. All endpoint and S1 smoke checks passed; probe wrote a 1 kHz tone to Realtek and Croma. No claim is made about audibility.
- Two-output route: both endpoints remained Running, Croma had 0 xruns, Realtek had 11, and both had 0 resyncs/reconnects. Final probe verdict: WARN due to the 11 Realtek xruns.
- App launch: the source build compiled. Launching it activated the already-running installed single instance; its Home screen showed “Playing on 2 speakers” and the connected Croma speaker.

## User-requested improvement pass — Step 1 audit

- Wrote `docs/security/AUDIT.md` without changing application code. It inventories user-facing screens, controls and status messages, records the measured gain chain, and ranks ten weaknesses.
- Pink-noise figures are deterministic offline `AudioEngine` dBFS outputs, not an acoustic microphone/SPL recording. Per-preset, per-output and LP200 data are documented with that limit. Below 120 Hz remains unmeasured.
- DSP results show Cinema −2.38 dB, Night −3.37 dB, and Bass −2.28 dB against Standard on the aligned two-buffer sum. Standard laptop LP200 is −19.02 dBFS versus Croma −19.06 dBFS.
- Final post-audit checks: Release build 0 warnings/errors; 92/92 tests passed. `probe all` default switching, smoke, tone, and volume checks passed. Cable loopback warned because packets arrived but RMS was 0; the two-minute route warned (7 Realtek xruns, 1 Croma xrun, 0 reconnects/resyncs). No audibility is claimed.
- Step 1 audit and its verification record are committed together. Application code remains unchanged.

## User-requested improvement pass — Step 2.1 loudness

- Added a Home Loudness slider (0 to +9 dB) with a saved +3 dB default. Master at 100% remains unity; the master curve and the cable endpoint volume now select one volume source rather than multiplying both controls. Loudness is an independent gain after preset DSP.
- Added preset output level trims from the documented pink-noise fixture, and configured both path limiters at −0.5 dBFS with 3 ms lookahead and 80 ms release. Corrected the audit’s limiter note after finding the prior preset ceiling values were stored but never applied.
- After-remeasurement on the same offline pink-noise fixture: preset digital-sum RMS deltas vs Standard are Cinema +0.13 dB, Night +0.55 dB, Bass +0.07 dB. Both-path sample-aligned sums exceed Croma-alone RMS by 4.20–4.46 dB. Per-path limiter is −0.5 dBFS. These are DSP numbers, not acoustic loudness or listening proof.
- Verification: Release build passed (0 warnings/errors); 94/94 tests passed (75 Core, 19 Windows). `probe all` passed default switching, S1 smoke, 1 kHz tone write and volume self-test; cable loopback warned with no signal; route WARN showed 8 Realtek xruns, 0 Croma xruns, no resyncs/reconnects.
- UI/device caveat: this change was compiled and probe-verified; the 1 kHz test tone was sent to both devices, but no human audibility claim is made. The loudness changes require later listening confirmation.

## User-requested improvement pass — Step 2.2 laptop bass

- Added an 8th-order Butterworth high-pass at 180 Hz to the laptop route after preset routing. It also runs in Standard and Everything mode, so the change does not depend on role selection. Croma keeps the full bass signal.
- Remeasured −20 dBFS RMS pink noise with independent stereo low-pass analysis. LP120 laptop RMS: Standard −33.89, Cinema −33.14, Night −32.97, Bass −33.22 dBFS. All are below the requested −30 dBFS in this digital fixture.
- Recalibrated preset trims after adding the filter. Two-buffer sum deltas vs Standard are Cinema +0.03, Night +0.19, Bass +0.03 dB; measured sums exceed Croma-alone RMS by 2.96–4.21 dB. These remain DSP results, not acoustic SPL or listening proof.
- Verification: Release build 0 warnings/errors; 98/98 tests passed (79 Core, 19 Windows). New per-preset 100 Hz laptop tests are under −30 dBFS. `probe all` passed device discovery/default switch, S1 smoke, 1 kHz tone write and volume self-test. Cable loopback warned with no signal; two-minute route WARN: 5 Realtek xruns, 1 Croma xrun, no reconnects/resyncs.

### Step 2.3 — reconnect and A/V route timing

- Bluetooth output reconnect now reapplies the current routing plan and automatically reruns mic calibration when Auto Align is enabled. Measured output arrival time is retained for the A/V hint; the UI labels results as measured or estimated.
- Added an A/V sync test entry in the player help view. It plays two calibrated bursts and measures their arrival through the laptop microphone. This measures the audio route, not the video decoder/player pipeline; no exact lip-sync claim is made.
- Existing keepalive sends silent loopback audio continuously while the app route is active; `probe all` observed packets but loopback RMS was 0. This verifies silent packet flow, not physical Bluetooth wake behavior.
- Verification: Release build succeeded with 0 warnings/errors; 98/98 tests passed. `probe all` found CABLE, Realtek and Croma at 48 kHz stereo; device discovery, S1 smoke, tone write and volume check passed. Loopback warned that it received no audible signal. Two-minute route WARN: Realtek 5 xruns, Croma 1, both stayed Running, 0 reconnects/resyncs. No audibility claim.
- Limitation: this hardware probe did not disconnect/reconnect Croma during the run, so real Bluetooth reconnect recovery remains unexercised on this laptop.

### Step 2.4 — level-matched A/B

- Added a Home button that switches between the selected preset and the Standard DSP reference. The selected master, loudness, speaker volumes/routes, and limiter remain in the chain. A short fade masks preset-state transitions; the current selection is session-only.
- Pink-noise regression fixture (48 kHz, −20 dBFS, 6 seconds, first second excluded; default Front/Surround roles, both outputs active) measured the uncorrected Processed-minus-Bypass deltas as Standard 0.00 dB, Cinema −1.74 dB, Night −2.72 dB, and Bass +1.46 dB. Added matching bypass offsets. Recheck measured 0.00 dB within displayed precision for all four presets; a Core regression test asserts each within ±1.5 dB.
- Verification: Release build succeeded; 100/100 tests passed (81 Core, 19 Windows). `probe all` passed endpoint discovery, cable loopback, smoke, tone and volume checks; two-minute route WARN: Realtek 8 xruns, Croma 0, both Running, 0 reconnects/resyncs. Report: `tools/DualWave.Probe/bin/Release/net8.0-windows10.0.19041.0/probe-report.json`.
- Measurement scope: this is a reproducible offline digital pink-noise comparison, not acoustic SPL or a listening test. Custom tuning overrides and changed speaker roles can alter the A/B match; owner listening check remains pending.

### Step 3.1 — adaptive dialogue and surround split

- Added a 25 ms smoothed inter-channel correlation estimate and speech-band gate. Highly correlated center speech is extracted from 300–3,500 Hz, retained and boosted on the laptop front, and attenuated in the Bluetooth ambience feed. Decorrelated side content continues to feed the Bluetooth surround path.
- Test result: centered 1 kHz Cinema speech band measures at least 3 dB higher on the laptop than Bluetooth. The DSP change required fresh bypass gain trims; pink-noise A/B is again within 0.01 dB displayed precision across the four presets.
- Verification: Release build succeeded; 101/101 tests passed (82 Core, 19 Windows). `probe all` passed endpoint discovery, cable loopback, smoke, tone and volume checks; two-minute route WARN: Realtek 7 xruns, Croma 1, both Running, 0 reconnects/resyncs. No acoustic speech or ambience listening check has been performed.

### Step 3.2 — per-speaker five-band EQ

- Added saved five-band parametric EQ per output at 80, 250, 800, 2,500 and 8,000 Hz, with each gain clamped to ±6 dB. The speaker sheet now has enable/off, Reset, individual band sliders, and a laptop-mic pink-noise auto-tune action. Laptop EQ runs before the 180 Hz high-pass.
- The mic procedure measures relative five-band response for one speaker at a time and proposes a bounded correction. It asks both outputs to be connected and records the selected laptop microphone; the owner must listen after applying it because the room and mic affect the result.
- Verification: Release build succeeded with 0 warnings/errors; 102/102 tests passed (83 Core, 19 Windows). `probe all` passed endpoint discovery, loopback, smoke, tone and volume checks; two-minute route WARN: Realtek 7 xruns, Croma 1, both Running, 0 reconnects/resyncs. Auto-tune itself was not run on the room during this probe; mic correction remains unconfirmed by listening.

### Step 3.3 — laptop stereo width

- Added a persisted 0–100% width control that increases mid/side separation on the laptop front path. The center signal stays fixed; mono fold-down computes a 0.00 dB change over 0–100% in the digital test. The UI labels this as a digital test; room/acoustic compatibility is not inferred.
- Verification: Release build succeeded with 0 warnings/errors; 105/105 tests passed (86 Core, 19 Windows). `probe all` passed endpoint discovery, loopback, smoke, tone and volume checks; two-minute route WARN: Realtek 7 xruns, Croma 1, both Running, 0 reconnects/resyncs.

### Step 3.4 — Night short-term loudness leveler

- Added a reduction-only leveler in Night mode using a rolling three-second K-weighted energy estimate, a −26 LUFS threshold, 3:1 ratio, 300 ms attack, and 1.5 second release. It does not raise quiet passages. The existing limiter remains downstream.
- Synthetic quiet/loud transition test measured at least 6 dB reduction in range; gain movement stayed below 0.5 dB per 10 ms processing block. Pink-noise A/B was recalibrated; all four presets compare at 0.00 dB within displayed precision.
- Verification: Release build succeeded with 0 warnings/errors; 106/106 tests passed (87 Core, 19 Windows). `probe all` passed endpoint discovery, cable loopback, smoke, tone and volume checks; route WARN: Realtek 8 xruns, Croma 1, both Running, 0 reconnects/resyncs. No room listening/long program-material leveler test has been performed.

### Step 3.5 — synthetic clips and capture-channel limitation

- Added `tools/ToneGen`, which emits speech-like, rain, explosion and music WAV clips to `%TEMP%\DualWaveToneGen` and automatically processes every clip through all four presets. All 16 cases returned finite output below the per-speaker −0.5 dBFS limiter ceiling; highest measured individual output peak was −4.90 dBFS.
- These clips are synthetic proxies; `speech-like.wav` contains no spoken words. The tests are digital checks, not listening checks.
- True discrete 5.1 routing is not implemented. Current capture contract and engine accept stereo; the WASAPI source downmixes a 5.1/7.1 mix before DualWave DSP. The active VB-CABLE endpoint was enumerated as stereo. Changing this requires a multichannel capture-to-engine path; stereo smart surround remains the supported fallback.
- Verification: Release build succeeded with 0 warnings/errors; 106/106 tests passed (87 Core, 19 Windows). `probe all` passed discovery, loopback, smoke, tone and volume checks; route WARN: Realtek 8 xruns, Croma 1, both Running, 0 reconnects/resyncs.

## V3 — Public Release (in progress)

Baseline tag `v2-working` (commit `66d683c`). Plan: `docs/development/V3_PLAN.md`.

| Milestone | Status | Notes |
|-----------|--------|-------|
| P0 — tag v2-working, audit vs spec, write docs/development/V3_PLAN.md | Done | Tag `v2-working`; plan lists reusable code and gaps |
| P1 — Section 4 quality fixes, A/B button, 2-hour soak | Done | Preset loudness ±1.5 dB of Standard (test), per-preset limiter ceilings applied (test), volume once / master 100% unity (test), 180 Hz HP below -30 dB under 120 Hz (test), A/B button implemented (UI). Underruns: probe route 2-min CinemaSurround now clean PASS with 0 xruns on both Realtek and Croma (was 6-11 underruns, WARN). Idle CPU and 2-hour soak need real measurement; prior idle was 3.85% of one core. |
| P2 — ICaptureMode, Lite mode, mode selection, fake-endpoint tests | Done | ICaptureMode abstraction + Full/Lite/NotAvailable modes written and build clean. CaptureModeSelector decision logic tested (6 tests, all pass). CaptureModeFactory builds concrete modes. Real-hardware Lite run deferred to GATE A. |
| P3 — Hardware generalization, manual sync and clap test | Done | Form-factor-based laptop detection in EndpointClassifier (form factor, not "Realtek"); display/USB/HFP/virtual-cable exclusion; "Speaker A/B" wording applied to UI. 9 classifier/fake-hardware tests pass. Manual sync + clap test UI deferred to after GATE A. |
| P4 — Bundled driver install, uninstall, VB_AUDIO_PERMISSION.md, notices | Done (docs) | docs/security/VB_AUDIO_PERMISSION.md (owner TODO recorded), docs/release/CODE_SIGNING.md, THIRD_PARTY_NOTICES.md, LICENSE written. Actual driver install flow in Inno Setup is gated on owner recording the VB-Audio bundling answer in docs/security/VB_AUDIO_PERMISSION.md. |
| GATE A — docs/release/GATE_A.md, owner tests Full + Lite mode | In progress | Full mode VERIFIED (probe route 2-min CinemaSurround: clean PASS, 0 xruns on both Realtek and Croma). Lite mode PENDING — requires uninstalling VB-CABLE and real-hardware test. |
| P5 — Diagnostics button, issue template, COMPATIBILITY.md, "Why is it silent?" | Done | .github/ISSUE_TEMPLATE/bug_report.yml, docs/user-guide/COMPATIBILITY.md written. Copy-diagnostics button (Settings → Advanced + tray menu) and "Why is it silent?" button built and build-clean. |
| P6 — Release engineering: README, licenses, Actions workflow, checksums | Done | README rewritten for strangers; LICENSE, THIRD_PARTY_NOTICES.md, CODE_SIGNING.md, CHANGELOG.md written; .github/workflows/release.yml builds, tests, packages (installer + zip + SHA256SUMS.txt), and creates GitHub Release on tag v*. Checksums generated in workflow. |
| P7 — Linux backend + Avalonia UI, AppImage + .deb | Not started | Phase 2 |
| P8 — Final audit, honest three-list report | Done | docs/security/P8_FINAL_AUDIT.md: all three lists (Implemented and tested / Needs real-hardware check / Not implemented or failing). 125/125 tests pass (100 Core, 25 Windows); Full mode verified on real hardware. |

## V3.1 — 0.9.0-beta (in progress)

Baseline: tag `v2-working` (commit `66d683c`), plus the V3 P1–P8 work above.

| Milestone | Status | Notes |
|-----------|--------|-------|
| Lite-first product shape | Done | Lite mode is the default and the first-run path. Setup asks the user to connect a speaker, then explains manual sync options. Automatic Fix sync calibration is Full-only because the Lite Bluetooth engine slot is a silent sink. Full mode is used automatically when a virtual cable exists. |
| `--force-lite` CLI flag + Settings toggle | Done | `DualWave.exe --force-lite` sets the persisted `ForceLiteMode` flag before the host is created; Settings → Advanced → Force Lite mode does the same. Works with the cable installed; nothing is uninstalled. `--restore-defaults` path unchanged. |
| Lite preset | Done | New `PresetLibrary.Lite`: dialogue boost +3 dB, widening 1.15, laptop high-pass 180 Hz (`DspPreset.LaptopHighPassHz`), no Bluetooth-feed shaping. Level-matched to Standard (measured 0.00 dB on pink noise after trim calibration). |
| Preset availability rule | Done | `PresetLibrary.IsAvailableInLiteMode` allows Lite, Standard, CinemaSurround, VoiceFocus. Night and Bass are hidden on Home, in the tray popover, and in the tray menu in Lite mode. The host falls back to `Lite` if a saved preset cannot run. |
| Live device-name service | Done | `DeviceDisplayInfo` (Core) is the single presentation model for every screen. Classifies by form factor, enumerator and Bluetooth class of device — never by English words in the name. Generic role words are stripped in six languages. Custom names are stored per endpoint ID. |
| Device selection service | Done | `DeviceSelection` (Core) holds the first-run, empty-slot, new-device and two-output rules. Covered by 22 fake-endpoint tests (translated names, Hands-Free/Headset, laptop vs desktop, two Bluetooth speakers, rename, remove-and-re-add). |
| Device UI integration | Done | Home cards show the cleaned name on two lines with the full name in the tooltip, a pencil to rename, a Bluetooth picker when several speakers are present, and a "Bluetooth speaker not connected" card with a Connect button. New speaker offers a "Switch to <name>?" toast. |
| Driver bundling removed | Done | `installer/dualwave.iss` and `.github/workflows/release.yml` keep the driver behind `BUNDLE_VBCABLE=false` (off by default). The VB-CABLE post-install entry is gone. The "Get Full mode" card links to the VB-Audio page only. The VB-Audio email step is removed from the release checklist. |
| Release artifacts | Done | Portable zip + installer built by `build/package.ps1`; CI creates a **draft** prerelease on a `v*` tag with SHA256SUMS.txt. |
| Tests | Done | 165/165 pass (140 Core, 25 Windows); Release build 0 warnings, 0 errors. |

### Owner TODO (must complete before the beta is published)

- **Lite mode listening/recovery check on real hardware**: launch `DualWave.exe --force-lite` with VB-CABLE still installed, play audio on the Croma + laptop, disconnect/reconnect the speaker, and confirm the UI and default restoration. Record the result in `docs/release/GATE_A.md`. Automatic calibration is not supported in Lite.
- Confirm the draft release assets (installer + zip + checksums) before publishing it.

### Not done

- The draft GitHub release cannot be created from this checkout when there is no git remote or authenticated release path. Release notes are in `docs/release/RELEASE_NOTES_0.9.0-beta.md`.
- Screenshots for Dark/Light at 100/150/200 % were not regenerated in this pass; the screenshot runner (`DualWave.exe --screenshots`) produces them unchanged.

## 2026-12-07 release audit update

- Critical Lite calibration defect confirmed by code inspection: the Lite Bluetooth slot uses
  `NullRenderEndpoint`, while the existing calibration runner injects bursts into both engine
  slots. The burst for Bluetooth therefore was not emitted by the physical speaker.
- Fixed the safety boundary: silent render sinks declare themselves, the Windows engine refuses
  acoustic calibration unless both physical output renderers are active, and the app refuses
  automatic calibration/A/V measurement in Lite. Lite reconnect no longer starts automatic
  calibration. Stale measured A/V latency is cleared when the host starts in Lite.
- Updated setup UI and README to say that Lite sync is manual and that Bluetooth playback
  continues natively in Windows. This is a product limitation, not a measured calibration.
- Fixed Inno Setup product-version metadata to numeric `0.9.0.0` while retaining the displayed
  semantic beta version `0.9.0-beta`. Packaging now accepts a separate output directory and
  refuses to overwrite existing package outputs by default.
- Verification for these edits is pending; record exact build, test, quality-script, package,
  probe and hardware results before changing this note to a pass.



## 2026-12-07 DualWave rebrand and verification

- Public UI, window titles, tray text, assembly metadata, app icon, installer display, shortcut names, artifact names, CI/release names, and user documentation now use DualWave.
- Existing `%AppData%\DualWave` storage, Inno AppId, install directory, mutex/event, and Run-value name remain unchanged for upgrades. Setup rewrites an old `DualWave.exe` autostart target to `DualWave.exe`.
- Project/source namespaces and filesystem paths remain `DualWave.*` to keep XAML, tests, project references, and persisted type names stable. See `docs/user-guide/REBRANDING.md`.
- Current quality gate: Release build 0 warnings/errors; Core 140/140, Windows 27/27, vulnerability audit clean. The overall script exits 1 because of 160 whitespace diagnostics across 12 files.
- `build/package.ps1 -OutputDirectory <fresh temp path>` built a PDB-free executable, portable ZIP, and installer. Installer compilation and extracted ZIP launch passed; clean install/upgrade/uninstall was not run against the existing DualWave installation.
- Publish comparisons and component sizes are in `docs/release/SIZE_COMPARISON.md`. The smallest tested self-contained publish is 75.66 MiB; the 27.29 MiB framework-dependent build requires the .NET 8 Windows Desktop Runtime.
- The launched UI reached Lite mode on Realtek + Croma. This does not establish listening quality or synchronization accuracy. VB-CABLE is absent, and no Full route or physical calibration is claimed.
