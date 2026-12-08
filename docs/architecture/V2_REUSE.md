# DualWave v2 — Reuse Inventory

This inventory records what the existing repository already provides before the two-speaker
change order is applied. The rule is to refactor in place: reuse the code below, and only
rewrite the parts that hard-code three outputs or the old render path.

## Reused unchanged

| Area | Code | Notes |
|---|---|---|
| Lock-free buffer | `src/DualWave.Core/Buffers/SpscRing.cs` | Single-producer/single-consumer ring with overwrite-oldest. |
| Jitter FIFO | `src/DualWave.Core/Buffers/JitterFifo.cs` | Stereo wrapper around `SpscRing`; used by both render paths. |
| Delay line | `src/DualWave.Core/Buffers/DelayLine.cs` | Fractional stereo delay with crossfaded tap changes; already supports the one-alignment model. |
| Resampler | `src/DualWave.Core/Resampling/VariableRateResampler.cs` | 64-tap, 512-phase windowed-sinc; bounded ±0.3 % correction. |
| Drift control | `src/DualWave.Core/Sync/DriftController.cs` | Per-output PI controller with hard-resync threshold. |
| Control serialization | `src/DualWave.Core/Engine/ControlActor.cs` | Single-reader command queue. |
| Reconnect state | `src/DualWave.Core/Engine/OutputStateMachine.cs` | Backoff 1/2/4/8/15/30 s matches the v2 Bluetooth care rule. |
| Diagnostic ring | `src/DualWave.Core/Engine/AudioLogRing.cs` | Allocation-free event queue for audio threads. |
| Loopback capture | `src/DualWave.Windows/Wasapi/WasapiLoopbackSource.cs` | Shared-mode event loopback reader; unchanged. |
| Cable keep-alive | `src/DualWave.Windows/Wasapi/KeepAliveRenderer.cs` | Silence-only stream that keeps loopback packets flowing. |
| Custom renderer | `src/DualWave.Windows/Wasapi/WasapiRenderEndpoint.cs` | Kept as `CustomWasapiRenderer` behind `"renderer": "custom"`. |
| Device notifications | `src/DualWave.Windows/Wasapi/EndpointNotifications.cs` | IMMNotificationClient wrapper; used for immediate Bluetooth return retries. |
| Default-device watchdog | `src/DualWave.Windows/DefaultDeviceWatchdog.cs` | Debounce plus five-per-minute reassert limit. |
| Default-device service | `src/DualWave.Windows/DefaultDeviceService.cs` | `IPolicyConfig` set/restore. |
| PolicyConfig interop | `src/DualWave.Windows/Interop/PolicyConfig.cs` | Vtable-order test already covers the COM contract. |
| Volume bridge | `src/DualWave.Windows/VolumeSync.cs` | Endpoint scalar/mute read and write with echo suppression. |
| Logging | `src/DualWave.Windows/AudioLogPump.cs`, `SerilogAuraLogger.cs` | Audio-thread drain and rolling file log. |
| Probe skeleton | `tools/DualWave.Probe/Program.cs` | Command dispatch, report object, endpoint listing. |
| Loopback/volume probes | `tools/DualWave.Probe/ProbeAudio.cs` | Loopback RMS/gap measurement, volume self-test, tone helper. |
| Route probe | `tools/DualWave.Probe/ProbeRoute.cs` | Ten-second metric printing and stress verdict thresholds. |
| Core tests | `tests/DualWave.Core.Tests/CoreTests.cs` | Ring, delay, drift, resampler, allocation, settings tests. |
| Fake endpoints | `tests/DualWave.Core.Tests/FakeEndpoints.cs` | Reusable capture/render fakes for the two-output tests. |

## Reused with a small change

| Area | Code | Change |
|---|---|---|
| Settings model | `src/DualWave.Core/Settings/AppSettings.cs` | Schema v2: two outputs, `strategy`, `window`, `loopbackFollowsEndpointVolume` default `false`. |
| Settings migration | `src/DualWave.Core/Settings/SettingsStore.cs` | Add v1 → v2 migration; keep v0 migration. |
| Router | `src/DualWave.Core/Engine/AudioEngine.cs` | Two delays/outputs; Bluetooth paths use a mono feed. |
| Router parameters | `src/DualWave.Core/Engine/EngineParams.cs` | `Laptop` and `Bluetooth` replace `Front`/`Speaker2`/`Speaker3`. |
| Role remap | `src/DualWave.Core/Engine/RoleRemapper.cs` | Two-slot rules from v2 §3.6. |
| Endpoint catalog | `src/DualWave.Windows/Wasapi/EndpointCatalog.cs` | Use the testable classifier; add classification to verbose diagnostics; keep the parent-tree/name fallback. |
| Windows engine | `src/DualWave.Windows/Wasapi/WindowsAudioEngine.cs` | Two paths; renderer selected through the strategy chain. |
| Probe | `tools/DualWave.Probe/Program.cs`, `ProbeRoute.cs` | Two-output selection; `baseline`, `tone`, `smoke`, `route`, `bt-stress`, `all`. |
| Tuning | `src/DualWave.Core/Settings/tuning.default.json`, `src/DualWave.Core/Settings/TuningStore.cs` | Add `renderer`, `smokeTestSeconds`, `openRetries`, `retryWaitMs`. |

## Replaced or retired

| Item | Disposition |
|---|---|
| `Speaker3` output slot | Removed from settings, router, remapper, Probe, and tests. |
| Three-output route (`Front` + two Bluetooth) | Replaced by `Laptop` + one `Bluetooth`. |
| Two-Bluetooth stress selection | Replaced by laptop plus one Bluetooth. |
| `WasapiRenderEndpoint` as the only renderer | Demoted to the optional custom renderer; `WasapiOutRenderer` becomes the default. |
| `Other` Bluetooth classification | Replaced by instance-ID/enumerator `BTH` detection plus name fallback. |
| Hands-Free endpoints in output choices | Excluded before selection and never opened. |
| 2 s silent baseline in `probe baseline` | Replaced by the v2 440 Hz, −20 dBFS, 5 s plain-`WasapiOut` baseline. |

## Hardware facts carried forward

- Croma is the default test speaker and already passed a tone test.
- TG113 fails at `GetBuffer` with `0x88890004` while Windows itself plays YouTube on it.
- TG113's stale render endpoint was observed as `NotPresent`/`CM_PROB_PHANTOM`; a stale endpoint
  must never be opened with `AudioClient`/`WasapiOut`. Re-fetch the `MMDevice` by ID before every
  retry, and let the device-state notification drive the next attempt.
- The target PC has VB-Cable installed. The Probe must not claim a pass without the required
  hardware run and the owner's audible confirmation.
