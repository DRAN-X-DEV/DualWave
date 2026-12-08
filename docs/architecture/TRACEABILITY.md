# DualWave Requirements Traceability Matrix

Scope: current DualWave Windows V3.1 beta — a laptop output plus one Bluetooth speaker. The
older three-output/TG113 requirement is superseded by the two-output change order. Rows below
include historical V2 requirements where useful; current mode limitations are recorded here.

Status values:

- `Verified` — implemented and exercised on the target hardware or by the stated automated check.
- `Implemented (Hardware Tested)` — runs on the target hardware; a subjective/listening check is still open.
- `Implemented (Core Tested)` — implemented with deterministic automated tests; not yet exercised on the target hardware.
- `Implemented (Fake Tested)` — wired into the engine and exercised with simulated endpoints.
- `Implemented (Needs Windows HW)` — code and tests exist; the specific real-hardware behavior has not been observed.
- `Not Started` / `In Progress` — incomplete.

| ID | Requirement | Section | Code location | Verification | Status |
|---|---|---|---|---|---|
| R1 | Offline; no login, ads, network code, or telemetry | 12.4 | Solution-wide; no `HttpClient`, socket, WebRequest, or telemetry packages | Source inspection (`grep` over `src/`) | Verified |
| R2 | Standalone packaged `.exe`, installer, and portable zip | 13 | `scripts/build/package.ps1`, `scripts/installer/dualwave.iss`, `.github/workflows/build.yml` | Release publish and Inno compile passed; extracted ZIP launched with DualWave title. Clean install/uninstall and installed `--tray-test` remain pending. | Implemented (Install Test Pending) |
| R3 | Capture system audio through a virtual cable without a feedback loop | 6.4, P2 | `src/DualWave.Windows/Wasapi/WasapiLoopbackSource.cs`, `KeepAliveRenderer.cs`, `WindowsAudioEngine.cs` | `probe loopback`/`probe all` on VB-CABLE; cable is never an audible output | Verified |
| R4 | Play simultaneously on the laptop speakers and one Bluetooth speaker | 6.6, V2 | `WindowsAudioEngine.cs`, `WasapiOutRenderer.cs`, `RoutingPlan.cs` | `probe route --minutes 2` with Realtek + Croma: both Running, 0 reconnects, 0 resyncs, 6 laptop/1 Bluetooth underruns (WARN); **no owner listening check** | Implemented (Hardware Tested; listening pending) |
| R5 | Resampling across 44.1/48/96 kHz without pitch change or crackle | 6.8 | `src/DualWave.Core/Resampling/VariableRateResampler.cs` | `ResamplerTests` (frequency, ratio, allocation) | Implemented (Core Tested) |
| R6 | Per-output clock-drift control | 6.8 | `src/DualWave.Core/Sync/DriftController.cs`, `src/DualWave.Core/Buffers/JitterFifo.cs`, `scripts/tools/DriftSim/` | `DriftControllerTests`, 1-hour `DriftSim`; real route drift observed | Implemented (Core Tested) |
| R7 | Hot-plug and Bluetooth-drop resilience with automatic reconnect | 6.9, 6.10 | `OutputStateMachine.cs`, `RoleRemapper.cs`, `ControlActor.cs` | Fake-endpoint reconnect/remap tests; real disconnect/reconnect not performed | Implemented (Fake Tested) |
| R8 | Switch the Windows default output and always restore it | 6.3, 12.2 | `src/DualWave.Windows/DefaultDeviceService.cs`, `src/DualWave.Windows/Lifecycle/DefaultDeviceRecovery.cs`, `src/DualWave.Windows/DefaultDeviceWatchdog.cs` | Default-switch probe; snapshot/lock/recovery unit tests; `--restore-defaults` guard; real crash test pending | Implemented (Hardware Tested; crash pending) |
| R9 | Per-speaker delay 0–500 ms with click-free changes | 7.1, 7.2 | `src/DualWave.Core/Buffers/DelayLine.cs`, `LatencyAligner.cs` | Impulse/fractional/crossfade/edge tests; real UI calibration used | Implemented (Core Tested) |
| R10 | Auto-align using a two-burst microphone measurement | 7.3 | `src/DualWave.Core/Sync/Calibration.cs` (`TwoBurstCalibrator`, `CalibrationSession`), `src/DualWave.Core/Sync/LatencyAligner.cs`, `src/DualWave.Windows/Wasapi/WindowsAudioEngine.cs` | Historical Full-mode Croma run: 5/5 valid, delta 230.3 ms; Lite mode is explicitly rejected because its Bluetooth slot is a silent sink; **no listening check** | Full: Implemented (Hardware Tested); Lite: unavailable by design |
| R11 | Four presets: Standard, Cinema Surround, Night Dialogue, Bass Theatre | 8.5 | `src/DualWave.Core/Dsp/DspPreset.cs` (`PresetLibrary`) | Preset smoke tests; real Cinema route; other presets not listened to | Implemented (Core Tested) |
| R12 | Roles Everything/Front/Surround & Bass (V2 two-output roles) | 8.4, V2 | `SpatialRouter.cs`, `RoutingPlan.cs` | Role unit tests; real UI role controls | Implemented (Core Tested) |
| R13 | Dialogue band 300 Hz–3.5 kHz routed to the laptop front | 8.2 | `SpatialRouter.cs` | `RoleTests` dialogue-band checks | Implemented (Core Tested) |
| R14 | Mid/side widening, Haas delay, FDN reverb on the surround path | 8.2, 8.6 | `MidSide.cs`, `FdnReverb.cs`, `HaasDelay` in `SpatialRouter` | `MidSideTests`, `ReverbTests`, preset smoke tests | Implemented (Core Tested) |
| R15 | Night compressor | 8.6 | `Compressor.cs` | `CompressorTests` (static curve, attack/release) | Implemented (Core Tested) |
| R16 | Bass enhancer for small Bluetooth speakers | 8.6 | `BassEnhancer.cs` | `BassEnhancerTests` (harmonics, high-pass) | Implemented (Core Tested) |
| R17 | Master volume and mute | 8.7 | `AudioEngine.cs`, `VolumeSync.cs`, `RealAudioHost.PollVolume` | Core volume-curve tests; `--selftest` PASS; cable-volume follow | Implemented (Hardware Tested) |
| R18 | Per-speaker volume 0–150 %, mute, solo | 8.7, 10A.3 | `src/DualWave.Windows/Wasapi/WindowsAudioEngine.cs` (`Path`), `src/DualWave.App/ViewModels/MainViewModel.cs`, speaker sheet views | Volume-curve tests; real UI volume/mute/solo | Implemented (Hardware Tested) |
| R19 | Live level meters | 8.8 | `MeterBank.cs`, `MainViewModel.OnTick` | `MeterTests`; real UI meters update in both themes | Verified |
| R20 | Bluetooth status panel | 11 | `src/DualWave.Windows/Lifecycle/BluetoothMonitor.cs`, `src/DualWave.App/Services/RealAudioHost.cs` | WinRT monitor, battery property and RFCOMM reconnect trigger implemented; live battery not observed | Implemented (Needs Windows HW observation) |
| R21 | System tray and tray popover | 10.4, 10A.3 | `src/DualWave.App/Services/TrayIcon.cs`, `TrayController.cs`, `Views/TrayPopover*` | `--tray-test` PASS; close-to-tray and second-instance activation; 6 screenshots | Verified |
| R22 | Autostart and clean exit | 12 | `src/DualWave.Windows/Lifecycle/AutostartRegistration.cs`, `src/DualWave.App/App.xaml.cs` | Registry round-trip tests; autostart writes `"<exe>" --tray`; clean-exit restore implemented | Implemented (Hardware Tested) |
| R23 | Apple-style graphite-and-silver DualWave look | 10A | `Themes/`, `Controls/`, `assets/branding/` | 54 screenshots at 100/150/200 % in Dark/Light, including tray popover | Verified |
| R24 | First-run setup flow | 10A.3 | `src/DualWave.App/Views/SetupWindow.xaml`, `src/DualWave.App/Views/SetupWindow.xaml.cs`, `src/DualWave.App/Views/MainWindow.xaml.cs` | `--fake-audio` walkthrough; real first-run walkthrough not performed | Implemented (Needs Windows HW) |
| R25 | A/V lag readout and player help | 7.5 | `src/DualWave.Core/Sync/LatencyAligner.cs` (`AvLagEstimator`), `src/DualWave.App/ViewModels/MainViewModel.cs`, `src/DualWave.App/Views/AvHelpView.xaml` | Unit tests; real UI shows 324 ms with player instructions | Verified (estimate) |
| R26 | Auto-remap roles when a speaker is missing | 6.10 | `RoleRemapper.cs`, `WindowsAudioEngine.PublishPlan` | Fake missing-Bluetooth/missing-laptop cases; real disconnect not performed | Implemented (Fake Tested) |
| R27 | Tuning file with hot reload | 8.10 | `src/DualWave.Core/Settings/TuningStore.cs`, `RealAudioHost` | `TuningStoreTests`; file-watcher wired to plan rebuild | Implemented (Core Tested) |
| R28 | Probe tool for hardware verification | 14.5 | `scripts/tools/DualWave.Probe/` | `devices`, `all`, `route`, `calibrate`, `avlag` run on Realtek + Croma | Verified |
| R29 | Crash recovery of default devices | 12.2 | `src/DualWave.Windows/Lifecycle/DefaultDeviceRecovery.cs`, `running.lock`, `defaults.snapshot.json` | Atomic snapshot/lock/restore tests; real kill-and-restart not performed | Implemented (Needs Windows HW) |
| R30 | All automated tests green | 14 | `tests/DualWave.Core.Tests/`, `tests/DualWave.Windows.Tests/` | `scripts/build/quality-check.ps1` on 2026-12-08: 143 Core + 27 Windows = 170 passed; format verification, Release build (0 warnings/errors), and NuGet vulnerability audit passed. | Automated quality gate passed; physical hardware checks remain open |
| R31 | DualWave public branding with DualWave upgrade compatibility | Release | `src/DualWave.App/`, `scripts/installer/dualwave.iss`, `scripts/build/package.ps1`, `.github/workflows/`, `docs/user-guide/REBRANDING.md` | Release build, full tests, Inno compile, extracted ZIP launch, metadata inspection, and compatibility identifier regression test | Implemented; in-place upgrade install test pending |

## Current beta-specific status

| Requirement | Implementation | Verification status |
|---|---|---|
| Lite-first, no driver install or download | `RealAudioHost.BuildAsync`, `--force-lite`, Settings → Advanced | Automated mode-selection coverage exists; current hardware check pending |
| Never bundle VB-CABLE in public beta | Installer and CI default `BUNDLE_VBCABLE=0`; app only opens VB-Audio page by user action | Package contents inspected; no cable files present |
| Lite calibration must not claim a physical measurement | Silent sinks are marked; engine and app guard calibration; Lite setup explains manual delay | Regression and full test suite passed; physical Full calibration still requires VB-CABLE and hardware |
| Lite presets and device identity | `PresetLibrary`, `DeviceDisplayInfo`, `DeviceSelection` | Core and Windows tests passed; physical device matrix remains pending |
| Public beta metadata and unsigned installer note | App version `0.9.0-beta`; installer file metadata numeric `0.9.0.0`; docs say “More info → Run anyway” | PE metadata inspected and Inno installer compiled |

## Deliberately not claimed

- Audible sync quality or sound quality on the real laptop + Croma pair.
- Lite mode device recovery and listening behavior on physical hardware.
- That the Croma's live battery percentage was read (the monitor is implemented; the endpoint
  was absent during the final M6 on-hardware check and is active now).
- A real crash followed by automatic default-device recovery.
- A real first-run wizard walkthrough on the target machine.
- A clean, xrun-free two-minute route; the measured run stayed Running with zero reconnects
  and zero resyncs but logged underruns.
