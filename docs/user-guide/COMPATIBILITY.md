# Compatibility matrix

Users can add rows through pull requests. Rows not based on a submitted test are
marked "untested". Public beta qualification targets Windows 11 x64. The table includes historical engineering results, so use the candidate's [publication status](../release/PUBLICATION_STATUS.md) for current evidence.

## How to add a row

Test DualWave on your PC, then open a pull request that adds a row to this table
and, if possible, attach the diagnostics text from Settings → Advanced → Copy
diagnostics.

| Laptop / PC model | Windows version | Bluetooth speaker | Mode | Result | Tested by |
|---|---|---|---|---|---|
| Dell G16 | Windows 11 | Croma 10W CRSP1520 | Full | Historical Full-mode probe: both outputs Running for 2 min, 0 reported underruns. Listening and acoustic timing were not measured. | Owner |
| Dell G16 | Windows 11 | Croma 10W CRSP1520 | Lite | untested | |
| — | Windows 10 2004+ | — | Full | untested | |
| — | Windows 10 2004+ | — | Lite | untested | |
| — | Windows 11 | — | Full | untested | |
| — | Windows 11 | — | Lite | untested | |
| — | Any | Any | Any | Silent output / default not restored | untested |

## Deliberately untested

- macOS is out of scope.
- Linux CI tests the portable Core library. The desktop app requires Windows.
- Use the Bluetooth stereo (A2DP) profile for playback. Hands-Free audio is unsupported.
- TG113 is out of scope (V2 decision); do not use it in compatibility rows.
