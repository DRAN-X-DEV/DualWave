# Gate 2 — two-burst calibration and A/V lag

Gate 2 is **waived by the owner** (all gates were waived before M3). This file records the real evidence that was collected anyway; it is not a stop point.

## What was tested

- Commit under test: M4 working tree on top of `ad545db` (M3 DSP).
- `dotnet build DualWave.sln -c Release`: 0 warnings, 0 errors.
- `dotnet test DualWave.sln -c Release --no-build`: 77 passed (73 Core, 4 Windows).
- Real hardware: `Speakers (Realtek(R) Audio)` + `Headphones (Croma 10W CRSP1520)`, laptop microphone `Microphone Array (Intel® Smart Sound Technology for Digital Microphones)`.
- Preset: `CinemaSurround`; tuning profile: Balanced (50 ms).

## Two-burst calibration — PASS (measurement), no listening check

`probe calibrate --preset CinemaSurround` opened both outputs on S1, injected the two independent 300 Hz–6 kHz noise bursts at the same internal sample index, and recorded five runs from the laptop microphone.

```
run 1/5: laptop 265.2 ms, bluetooth 485.8 ms, delta 220.6 ms
run 2/5: laptop 332.4 ms, bluetooth 560.0 ms, delta 227.6 ms
run 3/5: laptop 323.9 ms, bluetooth 562.7 ms, delta 238.8 ms
run 4/5: laptop 334.2 ms, bluetooth 564.4 ms, delta 230.3 ms
run 5/5: laptop 327.6 ms, bluetooth 558.3 ms, delta 230.7 ms
T_laptop=327.6 ms, T_bt=560.0 ms, delta=230.3 ms (5/5 valid)
Recommended delays: laptop=230.3 ms, bluetooth=14.0 ms
```

- All five runs passed the peak-to-median threshold and the ±20 ms consistency check; the reported delta is the median of the five per-run deltas.
- The absolute arrival times include microphone capture start-up, so they are stored only for the delta. The A/V readout uses the component estimate, not these absolute values.
- The result was saved as `measuredLatencyMs` for both outputs in `%AppData%\DualWave\settings.json`.
- **No listening check was performed.** The owner has not confirmed that the two bursts were audible or that the alignment sounds correct.

## A/V lag readout — PASS (estimate)

`probe avlag --preset CinemaSurround` printed:

```
Audio is about 324 ms behind video. In your video player, move audio EARLIER by about 324 ms
(VLC: Tools → Track Synchronization; mpv: audio-delay; MPC-HC: audio time shift).
Browser streaming cannot be adjusted.
```

This is the Section 7.5 estimate: capture buffer 50 ms + DSP 3 ms + FIFO 50 ms + resampler ≈0.7 ms + render buffer 50 ms + assumed Bluetooth radio 170 ms. It is not a measured A/V total; the 10.6 A/V sync test is still UI work.

## Two-output route — WARN (runs, but xruns)

`probe route --minutes 2 --preset CinemaSurround` after calibration:

```
Speakers (Realtek(R) Audio): state=Running, FIFO 10–20 ms, xruns 6, resyncs 0, reconnects 0, strategy S1
Headphones (Croma 10W CRSP1520): state=Running, FIFO 30 ms, xruns 1, resyncs 0, reconnects 0, strategy S1
WARN: routing ran; reconnects=0, xruns laptop=6 bluetooth=1
```

Both outputs stayed `Running` for the full two minutes, with zero reconnects and zero resyncs. The laptop path logged six underruns; Croma logged one. The run therefore proves the route stays alive, but it is not a clean xrun-free pass and it did not include an audible film soundtrack.

## Honest status

| Item | Status |
|---|---|
| Two-burst calibrator, FFT analysis, median/consistency checks | Implemented and tested |
| Real laptop + Croma calibration | Implemented and tested (measurement only) |
| A/V lag estimate and player instructions | Implemented and tested |
| `probe route --minutes 2` with Croma | Runs; WARN due to 6 laptop / 1 Bluetooth xruns |
| Audible confirmation of alignment | **Not performed** |
| TG113 | Still disconnected/stale; not used |

Gate 2 remains waived; M5 (UI) can start.
