# Bundled Full mode driver

DualWave Setup should offer an optional signed virtual audio driver. A user can install it from the same installer with one administrator approval, then use Night, Bass and automatic calibration without a separate VB-CABLE download. Lite continues to work without installing a driver.

## Prototype and integration

1. Build a separate x64 driver project with the Windows Driver Kit. Use [Microsoft SysVAD](https://learn.microsoft.com/en-us/samples/microsoft/windows-driver-samples/sysvad-virtual-audio-device-driver-sample/) as a reference for exposing a WaveRT render endpoint. Give the package a unique hardware ID. Verify the endpoint returns actual source audio through WASAPI loopback, including silence and stream restarts. SysVAD's simulated loopback is insufficient.
2. Identify the endpoint by hardware identity in the Windows adapter. Feed it to the existing Full capture mode, which already loops back an active virtual cable and renders to both physical speakers. Test coexistence with existing VB-CABLE installs and keep Force Lite available.
3. In a disposable Windows VM, test install, upgrade, removal, interrupted setup and recovery after the app crashes while the virtual endpoint is the default. Verify the driver can be removed without leaving Windows audio routed to it.
4. On physical hardware, verify both outputs, DSP presets, calibration, Bluetooth reconnect and sustained playback. Compare CPU, latency and dropout counts against the existing Full route.
5. Obtain a production signature and validate the signed package before adding it to Setup. Keep the elevated step scoped to the optional driver. Measure the finished installer and installed footprint.

The current Desktop installer predates this work. It still requires VB-CABLE for Full mode. The checked build environment did not expose a WDK kernel header or a Visual Studio C++ installation through the standard discovery paths. A WDK build environment and a disposable Windows test system are needed for the prototype.
