# DualWave beta hardware session 01

Candidate: 0.9.0-beta, self-contained Windows x64 Release (ReadyToRun and compression).
Base Git commit: 3fa739d8228dd893606bc175778b21c330336eec.
This candidate includes uncommitted source. Its source file hashes are in the local
artifacts/hardware-beta-01/SOURCE-SHA256.txt manifest.
Manifest SHA-256: C940DCEA60F9997D75D6A3A7E80A70CDEEB8CC4E4D44E5B904909996FBC907D1.

## Test 01 — portable launch, two outputs, and clean exit

1. Exit any running DualWave instance using Exit in the tray. In Windows Sound
   settings, note the current default playback device. Connect the built-in
   speakers and a Bluetooth stereo speaker if available, or choose any two
   distinct playback devices.
2. Extract the candidate ZIP into a new folder and run DualWave.exe. In Settings
   set Primary output and Secondary output. Select Balanced. In Windows,
   use a locally available stereo track through an app following the system default.
   Start at a comfortable volume. Listen from each output for 30 seconds.
3. Exit from the tray and check whether the original Windows default returns
   and the track still plays normally.

Expected: The app opens and both selected endpoints are audible without silence,
repeated audio, crackles, or dropouts. On exit, Windows resumes using the original
default device. Record any apparent echo separately as a timing observation.

Report: Windows version, both device models and their assigned roles, whether
each was audible, any symptoms and when they began, and the default device before
launch and after exit. Use the same pair for the next test when possible.

## Evidence status

Test 01 is untested until the operator reports results. Subsequent stages will
compare playback against native Windows, measure synchronization, log device
pairs and real-world usage, measure resources, and verify installer lifecycle in
a disposable Windows profile. Existing release blockers include worker shutdown
after timeout and capture recovery after format invalidation.

## Candidate verification

- Passed the quality gate with zero build warnings or errors and 173 tests
  (146 Core and 27 Windows). Formatting and NuGet advisory checks passed.
- Inno Setup compiled successfully. The staged payload contains the app,
  tuning defaults, branding and license notices.
- The executable extracted from the portable ZIP matched the publish executable
  by hash. Its tray smoke test opened the popover and exited successfully.
- Installer execution is pending in a disposable profile. This host already
  has an existing DualWave installation.
- Current public beta decision is NO-GO pending the physical audio and installer gates.
