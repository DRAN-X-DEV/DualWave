# DualWave current-build audit

Date: 2026-12-05. Build audited: commit `471b5da` (baseline documentation only; no application code changes).

## Scope and measurement limits

The laptop endpoints enumerated by `probe all` were VB-CABLE Input, Realtek laptop speakers, and the Croma 10W CRSP1520 Bluetooth speaker. All enumerated render endpoints reported 48 kHz, stereo. The app showed both speaker paths as running. Windows audio enumeration and route-state checks are not evidence that a listener can hear either device.

The pink-noise figures below are **offline digital DSP measurements**, not microphone measurements, acoustic SPL measurements, or listening results. A deterministic stereo pink-noise signal at −20.00 dBFS RMS and −7.53 dBFS peak was processed by the current `AudioEngine` at 48 kHz for six seconds per case; the first second was excluded. The low-band field is RMS after a 200 Hz low-pass filter, so it is a low-band proxy rather than a brick-wall band measurement. The “Both” row adds the two rendered device buffers sample by sample; it does not model room acoustics, Bluetooth timing drift, or physical speakers. No calibrated SPL microphone was available, so absolute room loudness and the requested acoustic pink-noise levels remain unmeasured.

The profile loaded for this run had master 100%, mute off, laptop and Croma at 150%, roles `Everything`/`Everything`, and preset `Standard`. Cable volume scalar was 1.000 and unmuted. The app was not using cable endpoint volume as the user-facing volume control. Windows endpoint scalar is reported separately from engine DSP gain.

## Full current gain chain

For the measured profile, the chain is:

`CABLE loopback samples → cable-volume compensation → master → spatial/preset DSP → per-speaker volume → per-speaker lookahead limiter → per-speaker delay → device render`

| Stage | Current observed/configured value | Effect |
|---|---:|---:|
| Cable endpoint scalar | 1.000, unmuted | 0.00 dB; compensation is 1.000 (0.00 dB) with endpoint-follow disabled |
| Master | 100%, unmuted | `VolumeCurve(100)=1.000` (0.00 dB) |
| Laptop volume | 150% | `VolumeCurve(150)=1.995` (+6.00 dB) |
| Croma volume | 150% | `VolumeCurve(150)=1.995` (+6.00 dB) |
| Standard preset | No preset gain | `DspPreset` field says −1.0 dBFS |
| Cinema | dialogue +3 dB; BT-mid −12 dB; surround 0 dB; reverb −14 dB; Haas 14 ms | `DspPreset` field says −1.0 dBFS |
| Night | dialogue +6 dB; BT-mid −18 dB; surround −9 dB; bass −4 dB; presence +3 dB; compressor on (−32 dB threshold, 4:1) | `DspPreset` field says −3.0 dBFS |
| Bass | dialogue +1 dB; BT-mid −9 dB; surround −6 dB; bass +4 dB; bass enhancer on | `DspPreset` field says −1.5 dBFS |
| Effective limiter implementation | one per output, default −1.0 dBFS; 3 ms lookahead, 80 ms release | The pre-change engine did not apply the differing preset ceiling fields |

The DSP applies a master/input gain, then a per-speaker curve, then the per-path limiter. The 150% speaker settings add about 6 dB on each path. Code review after the baseline measurement found that the engine did not call `Limiter.Configure`; therefore the old effective ceiling was the limiter's −1.0 dBFS constructor default on all presets, regardless of the values printed in the preset object. The active code has since been corrected in the Step 2 loudness change.

## Pink-noise DSP measurements

Values are dBFS RMS (or peak for the final column); `LP200` and `LP120` are RMS after independent per-channel 200 Hz and 120 Hz low-pass filters. `−120` means effectively silent in this offline buffer. Channel roles were `Everything`/`Everything` for every row.

| Output case | Preset | Laptop RMS | Laptop LP200 | Laptop LP120 | Croma RMS | Croma LP200 | Croma LP120 | Digital buffer sum RMS | Sum LP200 | Sum peak | Effective limiter ceiling |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Croma alone | Standard | −120.00 | −120.00 | −120.00 | −16.75 | −19.61 | −20.07 | −16.75 | −19.61 | −3.87 | −1.0 |
| Laptop alone | Standard | −13.97 | −17.03 | −17.52 | −120.00 | −120.00 | −120.00 | −13.97 | −17.03 | −1.92 | −1.0 |
| Both | Standard | −13.97 | −17.03 | −17.52 | −16.75 | −19.61 | −20.07 | −12.08 | −15.02 | +1.05 | −1.0 |
| Croma alone | Cinema | −120.00 | −120.00 | −120.00 | −18.97 | −26.05 | −28.31 | −18.97 | −26.05 | −6.51 | −1.0 |
| Laptop alone | Cinema | −16.36 | −25.18 | −28.47 | −120.00 | −120.00 | −120.00 | −16.36 | −25.18 | −4.66 | −1.0 |
| Both | Cinema | −16.36 | −25.18 | −28.47 | −18.97 | −26.05 | −28.31 | −14.46 | −22.55 | −1.57 | −1.0 |
| Croma alone | Night | −120.00 | −120.00 | −120.00 | −19.93 | −27.03 | −29.29 | −19.93 | −27.03 | −7.25 | −1.0 |
| Laptop alone | Night | −17.34 | −26.18 | −29.48 | −120.00 | −120.00 | −120.00 | −17.34 | −26.18 | −5.70 | −1.0 |
| Both | Night | −17.34 | −26.18 | −29.48 | −19.93 | −27.03 | −29.29 | −15.45 | −23.61 | −2.50 | −1.0 |
| Croma alone | Bass | −120.00 | −120.00 | −120.00 | −18.78 | −25.19 | −27.04 | −18.78 | −25.19 | −6.04 | −1.0 |
| Laptop alone | Bass | −16.36 | −25.18 | −28.47 | −120.00 | −120.00 | −120.00 | −16.36 | −25.18 | −4.66 | −1.0 |
| Both | Bass | −16.36 | −25.18 | −28.47 | −18.78 | −25.19 | −27.04 | −14.36 | −22.04 | −1.72 | −1.0 |

### Findings

- Compared with Standard's both-path digital sum RMS, Cinema is 2.38 dB lower, Night 3.37 dB lower, and Bass 2.28 dB lower. Each exceeds the requested ±1.5 dB preset window.
- In this DSP sum, both outputs are 4.42–4.67 dB above Croma alone depending on preset. This is **not** a physical-room measurement and cannot establish the combined acoustic loudness requirement.
- Standard laptop LP200 is −17.03 dBFS versus Croma −19.61 dBFS (laptop +2.58 dB). Across the original presets, laptop LP120 ranges from −17.52 to −29.48 dBFS.
- Standard's mathematical buffer sum peaks at +1.05 dBFS although each output's own limiter is below 0 dBFS. This sample-aligned arithmetic sum is not evidence of clipping at either physical endpoint.

## Probe/build baseline

- `dotnet build DualWave.sln -c Release`: passed, 0 warnings and 0 errors.
- `dotnet test DualWave.sln -c Release --no-build`: 92/92 passed (73 Core, 19 Windows).
- `probe all`: endpoint discovery, cable loopback, S1 smoke, volume self-test and route checks completed. It emitted a 1 kHz probe tone. The two-output route remained Running; Croma reported 0 xruns and Realtek 11 xruns; no resyncs/reconnects were observed. Overall probe verdict was WARN due to Realtek xruns. Probe does not perform calibrated pink-noise SPL measurements.
- Required post-audit rerun: build passed with 0 warnings/errors and tests passed 92/92. `probe all` passed default switching, S1 smoke, tone rendering and volume self-test; cable loopback warned because 1,001 packets had 0 RMS signal (maximum gap 11.45 ms); route warned with 10 Realtek xruns and 0 Croma xruns, 0 reconnects/resyncs. This is another WARN, not a clean hardware pass.
- Final Step 1 verification after the audit text was complete: build passed with 0 warnings/errors; tests passed 92/92. `probe all` passed default switching, S1 smoke, tone rendering and volume self-test. Cable loopback warned because packets arrived but loopback RMS was 0. The 2-minute route stayed Running and warned with 7 Realtek xruns, 1 Croma xrun, and no reconnects/resyncs. The variable xrun counts confirm the route is not yet stable.
- The open Home screen reported “Playing on 2 speakers” and showed “This laptop + Headphones (Croma 10W CRSP1520).” This is route status, not audibility validation.

## UI inventory and usability notes

1. **Home** — status headline/detail, Fix sync, master mute and 0–100% slider with decrement/increment, error panel and Fix it, laptop and Bluetooth speaker orbs, four preset tiles (Standard/Cinema/Night/Bass), expandable Surround slider, footer status, A/V lag help link, and toast messages. Speaker-orb clicks open the speaker sheet. The 100% master endpoint is unity in the DSP curve, but speaker volume is separately allowed to reach 150%; the UI does not explain the combined gain chain. “Playing on 2 speakers” means both streams report Running, not confirmed acoustic output. The A/V lag is an estimate.
2. **Speaker sheet** — connection badge; volume 0–150%; role selector (`Everything`, `Front`, `Surround & Bass`); automatic-sync toggle; 0–500 ms delay slider with ± buttons; mute, Solo, Test; More details expands measured latency, battery, trim (−50 to +50), and Reconnect now. Many controls are inside a sheet, so gain and role choices are not visible on Home.
3. **Settings** — Start with Windows, Start in tray, Close to tray; appearance selector; latency profile; laptop/Bluetooth output pickers; Re-check devices and Re-run setup; Advanced for capture source, “Use cable volume”, diagnostics, Open logs, Reset defaults; Done and autosave note. “Capture source” and endpoint-volume behavior are technical and are not explained in relation to master/speaker volume.
4. **First-run setup (five steps)** — welcome/cable detection with Get VB-CABLE and “I've installed it”; Bluetooth selection with Open Bluetooth settings, Check again, Use laptop only; Windows checklist (enhancements, Spatial Sound, 48 kHz, Hands-Free Telephony) and links to Windows settings; test each speaker and Fix sync; final review/finish. Installing a virtual cable and changing Windows options are multi-step dependencies that can confuse first-time users.
5. **Calibration sheet** — level bars, live calibration status/progress, instruction to keep the room quiet while two bursts play and laptop mic listens, result text, Try again, Done. It depends on microphone access and quiet conditions and has no visible accuracy/confidence indicator.
6. **A/V help sheet** — player-specific instructions for VLC, mpv, MPC-HC and a note that browser streaming cannot be adjusted; Got it closes it. Its number comes from route latency estimation, not a user-run video/audio synchronization test.
7. **Tray popover** — status, mute, master volume 0–100%, four preset shortcuts, per-speaker mute toggles/status, Pause routing, Open DualWave. No global hotkeys or separate volume popup are present.
8. **Design gallery** — internal visual showcase for typography, status pills, buttons, sliders, tiles and speaker cards; not an end-user playback screen.

### User-facing messages observed

Normal states include “Starting DualWave…”, “Let's get DualWave set up”, “Paused”, “Listening to your speakers…”, “Playing on laptop only”, “Speaker reconnecting…”, “Playing on 2 speakers”, “Audio is starting…”, “Windows is using your normal speakers.”, “We'll reconnect it automatically.”, “Checking your outputs…”, “Sync fixed. The speakers are aligned.”, “Both speakers must be playing before Fix sync can listen.”, “DualWave paused. Windows is using your normal speakers.”, “DualWave resumed.”, “Settings were reset to defaults.”, and “Audio is about N ms behind video — tap for how to fix”. Setup reports cable search and speaker-ready/not-responding status. Startup and route failures display exception text with Fix it or a toast; raw exception text can be technical, and repairs are split across setup, settings and speaker sheet rather than one diagnosis/action.

## Top 10 weaknesses ranked by impact on sound and use

1. **Realtek route stability is below target.** Latest `probe all` counted 11 laptop xruns (Croma 0) and returned WARN. Dropouts can dominate other sound improvements.
2. **Preset loudness is not matched.** Cinema, Night and Bass are 2.28–3.37 dB below Standard in the pink-noise DSP run, outside the requested tolerance; preset limiter ceilings also differ.
3. **Laptop carries bass that should be assigned to Croma.** Standard laptop LP200 is nearly equal to Croma's. Current roles are Everything/Everything and there is no 180 Hz all-preset laptop high-pass.
4. **The gain chain is opaque and permits +6 dB speaker gain.** Master at 100% is unity, but separate 150% speaker controls add +6 dB. There is no single Loudness control or visible limiter state.
5. **No level-matched processed/bypass comparison.** Presets and DSP changes cannot be judged with a quick fair A/B.
6. **Dialogue and ambient routing are basic under the measured role setup.** It does not intentionally keep centered speech on laptop while sending wide ambience to Bluetooth.
7. **A/V wording can imply more certainty than the estimate provides.** There is no built-in visual/audio sync test or confidence value.
8. **Bluetooth reconnect/idle behavior needs validation.** This probe observed no reconnect; silence keepalive and reconnect realignment were not exercised.
9. **Important actions are spread across Home, speaker sheet, Settings, tray and setup.** There is no one-tap quiet/silent diagnosis or global hotkey.
10. **No acoustic/per-speaker calibration or mono check is exposed.** Speaker trim exists, but no five-band mic EQ, widening control, mono-compatibility test or calibrated room-level report is available.

## Audit gate

Correction to the initial report: the first harness shared low-pass filter state between left and right channels. The stereo low-band figures above were rerun against the `v1-working` snapshot with independent filter state per channel. Full-band RMS readings are unchanged. Acoustic loudness, physical combined-output level, end-to-end latency accuracy, audibility, and two-hour xrun/CPU performance remain unmeasured or unverified.

## Step 2.1 — loudness update (digital DSP remeasurement)

The implementation now has one selected volume source: when “Use cable volume” is off, the master curve drives the route and 100% is 1.0 gain; when it is on, the CABLE endpoint scalar is applied linearly and the master is neutral. The loudness trim is a separate 0–9 dB gain, default +3 dB. Master and loudness gains are applied once after preset processing and before per-speaker gain. All outputs use a 3 ms lookahead, 80 ms release limiter configured at −0.5 dBFS.

Pink noise remeasured at −20 dBFS RMS, same 48 kHz six-second offline protocol and saved Everything/Everything roles, master 100%, loudness +3 dB, cable scalar 1.0, speaker volume 150%. Values remain dBFS DSP figures and sample-aligned two-buffer sums, not acoustic levels.

| Preset | Before both-path sum RMS | After both-path sum RMS | Difference from Standard after | Croma-alone RMS after | Laptop-alone RMS after | Digital sum peak after | Per-path limiter ceiling |
|---|---:|---:|---:|---:|---:|---:|---:|
| Standard | −12.08 dBFS | −9.29 dBFS | 0.00 dB | −13.75 dBFS | −11.30 dBFS | +3.05 dBFS | −0.5 dBFS |
| Cinema | −14.46 dBFS | −9.16 dBFS | +0.13 dB | −13.57 dBFS | −11.11 dBFS | +3.35 dBFS | −0.5 dBFS |
| Night | −15.45 dBFS | −8.74 dBFS | +0.55 dB | −12.94 dBFS | −10.80 dBFS | +4.25 dBFS | −0.5 dBFS |
| Bass | −14.36 dBFS | −9.22 dBFS | +0.07 dB | −13.58 dBFS | −11.25 dBFS | +3.47 dBFS | −0.5 dBFS |

On this offline fixture, all preset sums are within ±0.55 dB of Standard, and both-path digital sums exceed Croma-alone RMS by at least 4.2 dB. Per-path peaks remain limited to −0.5 dBFS; the two-buffer arithmetic sum peak can exceed 0 dBFS and is not a single endpoint signal. These numbers do not establish that real-room combined sound is louder, nor that the presets are perceptually level matched on program material. The Night preset uses a +4 dB output trim on this calibration fixture; this needs a later listening check.

## Step 2.2 — laptop bass routing update

The laptop path now has an 8th-order Butterworth high-pass at 180 Hz after preset routing, so it also applies to Standard and Everything roles. The Croma path remains full-range. Preset trims were recalibrated after adding this filter.

Remeasurement used independent per-channel LP200/LP120 filters, −20 dBFS RMS pink noise, +3 dB Loudness, 100% master, 150% per-speaker gain, and Everything/Everything roles. These are digital RMS results, not acoustic SPL:

| Preset | Laptop RMS | Laptop LP200 | Laptop LP120 | Croma RMS | Croma LP200 | Both-path sum RMS | Delta from Standard | Both vs Croma alone |
|---|---:|---:|---:|---:|---:|---:|---:|
| Standard | −13.83 | −27.01 | −33.89 | −13.75 | −16.61 | −10.79 | 0.00 dB | +2.96 dB |
| Cinema | −12.85 | −26.21 | −33.14 | −14.97 | −22.05 | −10.76 | +0.03 dB | +4.21 dB |
| Night | −12.68 | −26.04 | −32.97 | −14.78 | −21.88 | −10.60 | +0.19 dB | +4.18 dB |
| Bass | −12.93 | −26.29 | −33.22 | −14.86 | −21.27 | −10.76 | +0.03 dB | +4.10 dB |

All four laptop LP120 levels are below −30 dBFS by 2.97–3.89 dB in this fixture. Preset sums stay within +0.19 dB of Standard, and both-path arithmetic sums exceed Croma-alone RMS. Per-path limiter ceiling is −0.5 dBFS; arithmetic sum peaks can exceed it because the table adds two separate outputs. This passes the digital fixture checks, not the physical acoustic requirement.
