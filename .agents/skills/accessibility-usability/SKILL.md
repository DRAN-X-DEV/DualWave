---
name: accessibility-usability
description: Evaluate and improve DualWave usability, WPF accessibility, keyboard and screen-reader support, contrast, text scaling and error recovery. Use when changing user flows, controls, setup, diagnostics, themes or interaction states.
---

# Accessibility and Usability

## Review each flow

1. Identify the user's goal, required information, failure path and recovery action. Keep technical details out of the user flow unless they help the user decide.
2. Ensure every action works with keyboard alone, visible focus, logical tab order, accessible name/role/value and screen-reader announcements for meaningful state changes.
3. Verify light/dark/high-contrast themes, text contrast, non-color status cues, 100/150/200% scaling, localization expansion and minimum window sizes.
4. Use plain language for device unavailable, sync status, permission prompts and diagnostics. Explain the next action and avoid overclaiming latency/surround performance.
5. Keep UI responsive and preserve focus after async work, device refresh and window transitions.
6. Validate with WPF UI Automation/WinApp UI tooling and manual keyboard/screen-reader checks on Windows. Screenshots alone do not prove accessibility.

## DualWave-specific checks

- Distinguish the laptop and Bluetooth outputs with names and status text; do not rely only on icon/color.
- Make mute/solo, mode, calibration, reconnect and copy-diagnostics state discoverable to automation clients.
- Respect the tray popover's focus, dismissal, screen edge and keyboard behavior.
- Offer useful fallback instructions when Bluetooth or the optional cable is unavailable.

## References

- [WPF accessibility](https://learn.microsoft.com/dotnet/desktop/wpf/advanced/wpf-accessibility)
- [UI Automation overview](https://learn.microsoft.com/dotnet/framework/ui-automation/ui-automation-overview)
- [WPF threading model](https://learn.microsoft.com/dotnet/desktop/wpf/advanced/threading-model)
