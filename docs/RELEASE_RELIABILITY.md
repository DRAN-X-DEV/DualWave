# Release reliability review

## Changes and evidence

- WASAPI loopback checks for queued packets before waiting and converts samples directly into the destination. This removes a 32 KiB staging array per open capture source and one stereo copy per chunk. Channel mapping and accepted formats are unchanged. No measured CPU, startup, working set or acoustic improvement is claimed.
- Failed loopback initialization releases the partially opened resources. Capture disposal is idempotent.
- Windows CI uses the same packaging script as the release job. Hosted GitHub Actions execution remains unverified.
- The clean solution quality gate passed formatting, build, 172 tests and the NuGet advisory query. The new 500-block rapid gain and balance stress test also passed separately.
- The seeded +300 ppm one-hour drift simulation held between 36.08 and 43.77 ms around a 40 ms target, finished at 39.72 ms and reported zero underruns and resyncs.
- A targeted scan found no private-key or selected token signatures in current source or reachable history. Earlier local profile path findings remain in history.

## Release blockers and test plan

The current build needs physical playback and an isolated install profile. Enumeration and historical Realtek/Croma sessions do not qualify this build.

| Pair | Required check |
| --- | --- |
| Built-in + Bluetooth | Start, disconnect, reconnect, and measure acoustic skew before and after |
| Bluetooth + Bluetooth | Verify simultaneous stereo streams and reconnect each endpoint separately |
| Wired + Bluetooth and USB + Bluetooth | Swap output order and verify manual delay on the mirrored path |
| Wired + wired and headphones + speakers | Verify separate levels, mute, stereo balance and clean unity playback |
| HDMI + built-in | Replug the display and change its playback format |
| Different sample rates | Verify both paths with 44.1 and 48 kHz and observe drift and dropouts |

For each applicable pair, run both capture paths, record device types and mix formats, log FIFO fill and underruns over extended playback, and compare audible sync with the previous build under the same workload. Repeat calibration and device changes, exercise sleep/wake, restart, default-device changes, CPU load and constrained memory. Verify offline startup, keyboard navigation and DPI scaling. Run install, upgrade, uninstall and default recovery in a disposable profile.

Review follow-ups include worker shutdown when a device API stalls beyond the join timeout, capture recovery after format invalidation and broader channel-layout verification. These paths are not release qualified.
