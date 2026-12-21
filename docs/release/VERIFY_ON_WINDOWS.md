# Windows verification checklist

Use this checklist on the target Windows laptop with the **Realtek laptop speakers** and the
**Croma 10W CRSP1520** Bluetooth speaker. Tests that need a virtual cable apply to Full mode;
Lite-mode steps keep the installed cable and use `--force-lite`.

## 1. Build and automated checks

From the repository root, with the SDK pinned in `global.json` installed:

```powershell
dotnet build DualWave.sln -c Release
dotnet test DualWave.sln -c Release
dotnet run --project scripts/tools/DualWave.Probe -c Release -- devices
dotnet run --project scripts/tools/DualWave.Probe -c Release -- all
dotnet run --project scripts/tools/DualWave.Probe -c Release -- route --minutes 2 --preset CinemaSurround
```

Expected:

- Build: 0 warnings, 0 errors.
- Record the actual Core and Windows test counts from the current run.
- `devices`: CABLE Input, Realtek speakers, and the Croma speaker are listed; the Croma
  endpoint is `Bluetooth` and `Active`.
- `all` and `route`: both outputs stay `Running`, reconnect and resync counts are 0, and the
  final verdict is PASS or WARN with an explanation. Record the xrun counts.

The probe writes `probe-report.json` beside the probe executable. It contains the Windows
build, endpoint list/formats, verdicts, and metric time series.

## 2. First-run setup (manual)

1. Start `DualWave.exe` with a clean `%AppData%\DualWave` folder if possible.
2. Confirm Home opens. In Settings, select the Realtek laptop speakers and the
   Croma speaker.
3. Record the original Windows default output for each role before launch and check that the laptop speaker
   is not muted by Windows.
4. Play a familiar music track. Confirm sound comes from **both** the laptop and the Croma.
5. In the speaker sheet, adjust each output's volume, mute, and solo. Confirm the meters
   respond and the other output behaves as expected.
6. In Full mode only, open **Fix sync** and run the two-burst calibration in a quiet room.
   Confirm five runs are collected and a delay result is saved. Lite mode intentionally cannot
   calibrate the Windows-owned Bluetooth path; use the laptop speaker card's manual delay.
7. For a film scene, read the A/V value and set the player's audio delay to move audio
   earlier by that amount. Confirm the dialogue looks closer to lip-sync.

## 3. Presets and roles

Run each of the four presets on a film scene and a music track:

- Standard — clean stereo; with both outputs on **Everything** this must be a true bypass.
- Cinema Surround — wider front stage, dialogue remains on the laptop front.
- Night Dialogue — quieter passages raised, peaks controlled.
- Bass Theatre — more bass from the small Croma speaker.

Then check:

- Laptop role Front vs Everything.
- Bluetooth role Surround & Bass vs Everything.
- Manual delay 0–500 ms and Bluetooth trim −100…+100 ms; confirm changes are click-free.
- Auto-remap: disconnect the Croma and confirm the laptop switches to Everything and delay 0;
  reconnect and confirm the previous roles return.

## 4. Lifecycle, tray and defaults

1. Close the main window with **close to tray** enabled. The process must stay alive and
   the tray icon must remain.
2. Left-click the tray icon; confirm the popover shows both outputs, the A/V value, preset
   buttons, and working Pause/Resume.
3. Start a second copy of `DualWave.exe`; it must exit and bring the first window forward.
4. Exit from the tray. Confirm the process ends and the original Windows default output is
   restored.
5. Run `DualWave.exe --restore-defaults` while DualWave is running; it must refuse with exit
   code 1. Stop DualWave and run it again; it must succeed.
6. Kill `DualWave.exe` with Task Manager while it owns the default device. Start it again;
   it must restore the saved default snapshot before playing, then re-apply the cable.
7. Toggle **Start with Windows**, sign out/in, and confirm DualWave starts in the tray.
8. Disconnect/reconnect the Croma while playing; confirm the laptop keeps playing, the app
   shows reconnecting, and the speaker rejoins without restarting the app.
9. Suspend and resume Windows; confirm audio returns and both outputs are still running.

## 5. Bluetooth and A/V checks

- The Bluetooth panel should show the Croma connection status and battery percentage when
  Windows exposes it. Battery is optional; the connection state is required.
- Confirm the app never opens a Hands-Free/Headset endpoint for the Croma.
- Confirm the A/V readout is an estimate unless a measured total exists. Speaker calibration
  measures the **inter-speaker delta**, not absolute A/V latency.
- Confirm browser video is documented as not adjustable, and that a player offset works in
  VLC/mpv/MPC-HC.

## 6. Packaging checks

1. Run `powershell -ExecutionPolicy Bypass -File scripts\build\package.ps1`.
2. Confirm `artifacts\publish\DualWave.exe`, `artifacts\DualWave-portable.zip`, and (when
   Inno Setup 6 is installed) `artifacts\DualWave-Setup.exe` exist.
3. Extract the zip to a clean folder and run `DualWave.exe --version` and
   `DualWave.exe --tray-test`.
4. Install with the setup executable, confirm the Start Menu shortcut, then run
   `DualWave.exe --tray-test` from the installed folder.
5. Uninstall and confirm the program folder and the `HKCU\...\Run\DualWave` value are gone.

## Current evidence (2026-12-05)

| Check | Result |
|---|---|
| Build | PASS, 0 warnings / 0 errors |
| Automated tests | PASS, 92/92 (73 Core, 19 Windows) |
| `probe devices` with Croma | PASS; Croma active as Bluetooth A2DP |
| Real two-burst calibration | PASS measurement: 5/5 valid, delta 230.3 ms; **no listening confirmation** |
| A/V estimate | 324 ms (Cinema Surround, Balanced profile) |
| Real UI calibration | 219 ms result shown; **no listening confirmation** |
| `probe route --minutes 2` | Both outputs Running, 0 reconnects, 0 resyncs; 6 laptop / 1 Bluetooth underruns (WARN, not a clean xrun-free pass) |
| Tray icon/popover | PASS in `--tray-test`; close-to-tray and second-instance activation verified |
| Installer | Built, silently installed and uninstalled; installed exe ran `--tray-test` |
| CPU in tray, steady state | 3.85 % of one core (target under 5 %) |
| Audible sync/quality by owner | **Not performed** |
| Real crash/restore cycle | **Not performed** |
| Real UI first-run walkthrough | **Not performed** |
| Live battery reading | **Not observed** (Croma endpoint was absent during the final M6 test; it is active now) |

The items marked “not performed” are the remaining owner checks. Do not treat the automated
results as a substitute for listening to the two speakers together.

## General output selection verification

The renamed solution passed the Release quality gate on 2026-12-08 with 145 Core and 27 Windows tests. The Windows endpoint probe completed on the local host and reported Bluetooth, built-in and other endpoints. Enumeration establishes that Windows exposes these devices. It does not verify two-output playback, acoustics or recovery.

The previous Realtek and Croma results are historical. Run paired playback, volume, calibration and disconnect tests for wired, USB, HDMI, DisplayPort, headphone, soundbar and wireless combinations before adding compatibility claims. Verify clean install, upgrade, uninstall and default restoration in an isolated Windows profile.

## Exact-candidate beta acceptance

Record the source SHA, ZIP and installer SHA-256, Windows edition and build, device models and profiles, mix formats, test start time, and result for each step. Preserve the original audio defaults for the Multimedia, Console and Communications roles. Share redacted diagnostics and timing measurements.

1. On Realtek + Croma, start at a comfortable level. Compare two familiar local tracks with native Windows playback at matched loudness. Turn each output from low to normal, mute and unmute it, and raise it in small steps to the highest comfortable clean level. Record any echo, distortion, clipping, crackle, interruption or unexpected change in the other output.
2. Play a repeating click and record both speakers, equidistant from a microphone. Record the difference between the two click peaks with automatic alignment and after manual adjustment. Repeat after 60 minutes of music. Record the worst audible dropout, skew change, underruns, capture gaps and resyncs.
3. With playback active, disconnect and reconnect each output separately. Change a playback endpoint from 44.1 kHz to 48 kHz, switch Windows defaults, swap DualWave outputs, then sleep and resume Windows. Record the time until sound returns, whether the other output keeps playing, and whether the app needs a restart.
4. Verify the original Windows defaults after tray Exit. Use Task Manager to end DualWave during routing, then verify the watchdog or next launch restores the original defaults. Repeat in the optional virtual-cable mode where available.
5. Repeat playback and reconnect on a second pair, ideally USB + Bluetooth or wired + wired. For each pair report whether independent volume, timing and recovery behave as expected.
6. On a clean Windows 11 x64 VM snapshot with networking disconnected, confirm that no desktop runtime is installed separately. Use a standard user. Verify the package hashes, then install, open Home and confirm settings persist across exit. Extract the full portable ZIP into a separate folder and launch it.
7. Restore the VM snapshot, install the preceding compatible beta, and set a visible preference. Upgrade in place and confirm the preference, shortcuts and opt-in startup state. Uninstall and check that the executable, shortcuts and startup entry disappear. Verify default devices and record retained per-user settings separately.
8. Restore the snapshot and test cancellation or an induced write failure during upgrade in the disposable guest. Confirm the prior installation still launches and the old shortcuts and settings survive. Compare the guest's driver inventory before and after all installer tests.
9. For each mode, record five launches from process start to visible Home. Sample CPU, private working set, handle count and thread count at idle, during steady playback, and after ten reconnect cycles. Record sustained trends separately from individual spikes.
