# Gate 1 — two-output playback (laptop + one Bluetooth speaker)

Gate 1 is **not passed yet**. The V2 render path is implemented and the Bluetooth stress run passed, but TG113 is still disconnected and no one has confirmed audible laptop + Bluetooth playback.

Commits under test:

- `8dcbee8` M0: two outputs, endpoint classification, settings v2
- `5b34489` M1: `WasapiOut` render path, S1–S5 chain, retry/recovery, probe commands
- `def8acb` M2: routing plan, auto-remap, reconnect, volume-follow wiring

Build and automated tests:

- `dotnet build DualWave.sln -c Release`: 0 warnings, 0 errors.
- `dotnet test DualWave.sln -c Release --no-build`: 39 passed (35 Core, 4 Windows).
- The Windows tests include a fake-renderer integration test: Bluetooth faults mid-stream → laptop remaps to Everything with delay 0, keeps writing, reconnects, restores Front/SurroundBass and the 150 ms alignment.

## Probe results on this PC

`probe devices --verbose`:

- Croma: `Headphones (Croma 10W CRSP1520)`, Active, BTHENUM A2DP, 48 kHz float stereo, classified Bluetooth and offered.
- TG113: `Headphones (TG113)`, NotPresent (INTELAUDIO) and Unplugged (BTHENUM), both `0x88890004` when the mix format is queried, classified Bluetooth but not openable.
- Hands-Free/HFP endpoints are hidden and never offered.

`probe baseline --device Croma --seconds 5` — **PASS**:

```
Baseline device=Croma
DeviceId={0.0.0.00000000}.{7085777e-1241-4155-9d85-39d0732c780e}
State=Active
MixFormat=WAVE_FORMAT_EXTENSIBLE IEEE_FLOAT 48000Hz 2 channels 32 bit
Strategy=plain NAudio WasapiOut; Shared; EventSync; 200 ms; 440 Hz at -20 dBFS for 5 s
PASS: 5 s 440 Hz at -20 dBFS through plain WasapiOut
```

`probe baseline --device TG113 --seconds 5` — **FAIL (blocked by the disconnected endpoint)**:

```
DeviceId={0.0.0.00000000}.{3024dba6-4d9a-4069-a123-bca7c7db1570}
State=NotPresent
MixFormat=unavailable
FAIL: plain WasapiOut baseline threw 0x80131509
System.InvalidOperationException: Endpoint state is NotPresent, not Active.
```

`probe smoke` — **PASS**:

```
Smoke candidate: Headphones (Croma 10W CRSP1520) (48000 Hz, 2 ch)
  Strategy=S1 attempt=1 PASS hresult=n/a step=smoke opened
✔ Headphones (Croma 10W CRSP1520): strategy=S1
PASS: ✔ Headphones (Croma 10W CRSP1520) S1
```

`probe tone --device Croma --seconds 3` — **PASS** on S1. S4 (48 kHz auto-convert) and S5 (MME `WaveOutEvent`) also opened and wrote successfully in separate diagnostic runs.

`probe all` — completed with these verdicts:

| Check | Verdict |
|---|---|
| devices | PASS |
| default-switch | PASS |
| loopback | **WARN: no audible signal or packet gaps exceeded 50 ms** |
| smoke | PASS (Croma S1) |
| tone | PASS (1 kHz written to Realtek + Croma) |
| volume-selftest | PASS (engine must apply endpoint volume as gain) |
| route (2 min, Standard) | **WARN: reconnects=0, xruns laptop=8 bluetooth=1** |

The loopback warning means nothing audible was playing into the cable during the run. The route therefore exercised two live render paths with silence, not a film soundtrack.

`probe bt-stress --minutes 10` — **PASS**:

```
Preset=Standard; roles laptop=Everything bluetooth=Everything; delays laptop=150 ms bluetooth=0 ms
Speakers (Realtek(R) Audio): state=Running, FIFO 10.0 ms, drift -111 ppm, xruns 10, resyncs 0, reconnects 0, strategy S1
Headphones (Croma 10W CRSP1520): state=Running, FIFO 30.0 ms, drift -208 ppm, xruns 0, resyncs 0, reconnects 0, strategy S1
PASS: Bluetooth output reported 0.00 xruns per minute
```

Over ten minutes Croma stayed on S1 with 0 xruns, 0 resyncs, 0 reconnects and 0 capture gaps. The laptop path logged 10 xruns (1/min) but never stalled the Bluetooth path.

## What is still missing before Gate 1 can pass

1. **TG113 baseline**: reconnect TG113, confirm it is Active, and run `probe baseline --device TG113 --seconds 5`. It currently fails before any DualWave render code because Windows exposes only stale NotPresent/Unplugged endpoints.
2. **Audible ten-minute run**: play a film or YouTube for ten minutes with Croma connected and run `probe bt-stress --minutes 10` again. The run above passed electrically but carried silence; it is not evidence that both speakers were audible.
3. **Owner confirmation**: confirm that the laptop speakers and Croma play together, then reply `GATE 1 PASSED` with `probe-report.json`.

The current report is at:

```
C:\project dualwave\tools\DualWave.Probe\bin\Release\net8.0-windows10.0.19041.0\probe-report.json
```

## Honest scope notes

- No acoustic measurement or listening test was performed by the agent. The 440 Hz/1 kHz tones and the ten-minute route were written without exception; audibility is not claimed.
- The Bluetooth disconnect/reconnect path is verified with fake renderers only. A physical Croma disconnect was not performed.
- Standard preset routing is implemented (laptop stereo + Bluetooth dual mono, 150 ms laptop alignment). Cinema/Night/Bass DSP is M3; selecting those presets currently keeps the same two-output feed.
- Gate 1 remains **OPEN**.
