---
name: windows-native-ui-development
description: Build and maintain DualWave's WPF/XAML interface, usability, accessibility, dispatcher behavior, tray windows, themes and device controls. Use when changing user flows, views, view models or Windows interaction.
---

# Windows Native UI Development

## Project conventions

DualWave is a WPF app targeting `net10.0-windows10.0.19041.0`. Views and code-behind live in `src/DualWave.App/Views`, reusable controls in `Controls`, view models in `ViewModels`, and theme resources in `Themes`. Follow the existing MVVM/service boundary and inspect nearby screens before adding a control or window.

## UI change workflow

1. Trace the view model command/property to its service and engine effect. Keep device/audio operations behind services, not XAML code-behind.
2. Keep the Dispatcher responsive: await asynchronous work, report progress/state, and marshal only UI-bound updates. Never perform DSP, blocking device enumeration or long waits on the UI thread.
3. Preserve light/dark/high-contrast behavior, scaling at 100/150/200%, keyboard focus, accessible names, automation peers where needed, and sensible minimum window sizes.
4. Respect tray/popover ownership, activation, close-to-tray and single-instance behavior. Test keyboard/mouse dismissal and monitor/window-bound placement.
5. Update UI automation or screenshot procedures when a visual or interaction contract changes; verify on Windows for native behavior.

## References

- [WPF threading model](https://learn.microsoft.com/dotnet/desktop/wpf/advanced/threading-model)
- [Keep the UI thread responsive](https://learn.microsoft.com/dotnet/desktop/wpf/advanced/threading-model#single-threaded-app-with-a-long-running-calculation)
- [WPF accessibility](https://learn.microsoft.com/dotnet/desktop/wpf/advanced/wpf-accessibility)

## Accessibility and recovery

- Make actions keyboard accessible with visible focus, logical tab order, accessible name/role/value and screen-reader announcements for meaningful changes. Verify high contrast, non-color status cues, 100/150/200% scaling, localization expansion and minimum sizes.
- Distinguish laptop and Bluetooth outputs by name/status text. Expose mute/solo, mode, calibration, reconnect and diagnostics states to automation clients.
- Use plain language for missing devices, sync state and permission prompts; give the next recovery action and avoid latency/surround claims. Preserve focus through refreshes and asynchronous work. Screenshots do not prove accessibility.
- Validate UI Automation and manual keyboard/screen-reader behavior on Windows. Respect tray focus, dismissal, monitor edges and activation.
