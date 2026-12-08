# DualWave upgrade compatibility

New installs use DualWave program and data directories and the DualWave startup registry value. The installer preserves its AppId and can retain the previous program directory on upgrade. Existing AuraLink data directories take precedence to preserve settings, logs and default-device recovery.

The installer uses the old executable, shortcut and startup names for upgrade cleanup and migration. It shares the AuraLink single-instance mutex with the preceding version. The activation event and its regression tests retain the legacy name for the same reason. Git history and prior local packages retain their original identities.

Namespaces, project and solution names, and new artifact names use DualWave. Saved JSON slot and backend setting keys continue to load. The official source repository is https://github.com/DRAN-X-DEV/DualWave.
