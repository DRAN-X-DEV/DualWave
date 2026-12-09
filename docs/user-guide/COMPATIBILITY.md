# Compatibility matrix

Users can add rows through pull requests. Rows not based on a submitted test are
marked "untested". No audibility or sync-quality claim is made for any row.

## Platform qualification

The public beta is verified on Windows 11 x64. Windows 10 22H2 x64 is a legacy
target with deployment unverified. Windows 11 ARM64 is experimental and untested
on physical hardware.

## How to add a row

Test DualWave on your PC, then open a pull request that adds a row to this table
and, if possible, attach the diagnostics text from Settings → Advanced → Copy
diagnostics.

| Laptop / PC model | Windows version | Bluetooth speaker | Mode | Result | Tested by |
|---|---|---|---|---|---|
| Dell G16 | Windows 11 | Croma 10W CRSP1520 | Full | Both outputs Running; clean 2-min route, 0 underruns (probe route) | Owner |
| Dell G16 | Windows 11 | Croma 10W CRSP1520 | Lite | untested | |
| — | Windows 10 22H2 x64 (legacy) | — | Full | untested | |
| — | Windows 10 22H2 x64 (legacy) | — | Lite | untested | |
| — | Windows 11 | — | Full | untested | |
| — | Windows 11 | — | Lite | untested | |
| — | Any | Any | Any | Silent output / default not restored | untested |

## Deliberately untested

- macOS is out of scope.
- Linux is Phase 2 and not part of this matrix.
- Hands-Free / headset profile is never used; any row using it is invalid.
- TG113 is out of scope (V2 decision); do not use it in compatibility rows.
