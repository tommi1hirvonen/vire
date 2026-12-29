# Design

## Context

`BatteryMonitor` publishes a tooltip and one of five icon variants through the existing UI-thread callback. `TrayApplicationContext` owns the embedded ICOs and assigns the current image to WinForms `NotifyIcon`. `Vire.csproj` uses a separate teal `Vire.ico` for the executable.

## Goals / Non-Goals

**Goals**

- Update the artwork independently of battery sampling and keep WinForms icon assignment and disposal on the UI thread.
- Use the Windows shell preference with an event-driven update and no new runtime dependency.

**Non-Goals**

- Battery estimation changes, custom accent matching, and dedicated Windows contrast-theme artwork are outside this palette change.

## Decisions

- **Embed two palettes.** Retain the five current ICOs for Dark taskbars and add five prepared Light-taskbar ICOs. Match the current geometry and frame sizes. Use near-black for the outline and discharge fill, white for the inset, and a light neutral interior with a dark bolt where needed. Keep the purple and teal fills and dark bolts. Prepared frames allow explicit adjustment at 16 px and reuse the current embedded-resource mechanism. A global pixel inversion would also invert the colors that carry battery-state meaning.
- **Read and watch Windows mode.** Read the per-user DWORD `SystemUsesLightTheme` under `HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize` (1 for Light, 0 for Dark). Ignore `AppsUseLightTheme` for palette selection. Watch the personalization key with `RegNotifyChangeKeyValue`, rearm notifications and reread the value after changes, and marshal updates to the UI thread. Register the watch before the initial read where the key exists. Recover the watch if the key is created or replaced. Fall back to the Dark-taskbar palette on an unreadable initial value and retain the last known palette if a later read fails. Recheck on resume and taskbar recreation to recover from missed notifications.
- **Combine battery state and palette at presentation time.** Cache the last variant in `TrayApplicationContext`, starting with neutral. An accepted battery presentation updates the variant, and a Windows mode change reapplies the cached variant using the selected palette. Compare against the assigned icon to avoid redundant updates. WinForms restores the assigned icon when Explorer recreates the taskbar. Stop theme notifications before disposing the tray and cached icons, and ignore UI callbacks already queued after shutdown.

## Risks / Trade-offs

- A narrow white inset can disappear at 16 px. Inspect the embedded frames against the Windows tray at standard and scaled DPI before settling the exact inset width and charcoal shade.
- Accent and transparency settings can change the background within a single Windows mode. Verify the palettes on representative Windows 11 Light and Dark taskbars.
- The prior change owns the power-state requirement until its delta is synced. Sync `battery-state-tray-icons` before syncing this change so the modified requirement has a baseline.

## Migration Plan

Ship both palettes in the normal Windows build. The prior build restores the original artwork and behavior if rolled back.
