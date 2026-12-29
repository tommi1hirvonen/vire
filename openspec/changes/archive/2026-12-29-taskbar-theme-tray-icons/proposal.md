# Proposal

## Why

Vire's white battery outline blends into the light Windows 11 notification area. Windows lets users choose Light or Dark independently for the taskbar and for apps, so the tray icon needs to follow the Windows mode setting.

## What Changes

- Provide a Light-taskbar and a Dark-taskbar icon for each of the five battery states. Use a dark outline and light inset on Light taskbars, with a dark discharge fill and the existing purple and teal fills for charging and full.
- Select the palette at launch and update the displayed icon when Windows mode changes, using the current battery state and tooltip.
- Restore the matching state and palette after Explorer recreates the taskbar. Continue using the fixed teal executable icon.

## Capabilities

### New Capabilities

### Modified Capabilities

- `battery-tray-monitor` adapts its power-state artwork to Windows mode, building on the completed `battery-state-tray-icons` change. Sync that change's spec delta before syncing this follow-up.

## Impact

The change affects the embedded tray ICO resources, WinForms icon selection and lifetime, and Windows integration tests. It uses the current user's Windows personalization settings and the existing battery presentation callback.
