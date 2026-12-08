# GATE A — Full and Lite mode hardware checks

Updated: 2026-12-07. Historical results below are retained as evidence, but the full procedure
has not been repeated during this release pass. Neither mode has a human listening sign-off.

## Full mode — historical probe evidence

On 2026-12-05, the VB-CABLE, Realtek laptop endpoint and Croma Bluetooth endpoint were active.
The two-minute CinemaSurround probe had a historical clean run recorded in the V3 progress
notes, while other prior records show underruns. Treat Full mode as hardware exercised, not
as consistently xrun-free or approved by listening. The latest run must be repeated and its
xrun counts recorded before release.

## Lite mode — not yet hardware verified

Lite can be exercised without uninstalling VB-CABLE:

1. Leave the cable installed and connect the Bluetooth speaker.
2. Launch `DualWave.exe --force-lite` (or enable **Settings → Advanced → Force Lite mode**).
3. Run `DualWave.Probe devices` and confirm the Bluetooth endpoint is active and selected as
   the Windows default. Do not change the Windows default manually for this test.
4. Play audio and listen for normal Windows playback on Bluetooth and the mirrored laptop
   output. Disconnect and reconnect the speaker and confirm the UI state recovers.
5. Exit DualWave and confirm the previously saved Windows default is restored.

Automatic Fix sync and the microphone A/V measurement are intentionally unavailable in Lite.
DualWave's Bluetooth engine slot is a silent sink while Windows owns playback, so a test burst
there would not reach the physical speaker. Use the laptop speaker card's delay control for a
manual adjustment. No Lite calibration result should be reported as measured.

## Recorded checks

| Check | Full | Lite |
|---|---|---|
| Two engine slots Running | Historical probe evidence | Not freshly probed in this pass |
| Physical listening on both outputs | Not performed | Not performed |
| Acoustic calibration | Historical Full-mode runs exist; no listening sign-off | Unsupported by design |
| Disconnect/reconnect behavior | Not freshly exercised in this pass | Not freshly exercised in this pass |
| Default restoration on exit | Automated lifecycle coverage; hardware exit check not repeated | Not freshly exercised in this pass |

Do not describe GATE A as passed until the Lite listening/reconnect/default-restoration steps
have been completed and the owner confirms the results.
