# Proposal

## Why

Vire shows the laptop's power state in a tooltip. A colored tray icon with a lightning bolt for external power makes that state visible at a glance.

## What Changes

- Use the vertical battery artwork for the tray, with light purple for active charging, teal for a full battery on external power, white for discharging, and a neutral outline when none of those states can be confirmed.
- Show a simple lightning bolt centered inside the battery whenever it is charging or external power is confirmed, including when charging is paused.
- Use the teal-filled battery artwork as the executable icon.
- Update the tray icon from the same battery readings that drive the tooltip.

## Capabilities

### New Capabilities

### Modified Capabilities

- `battery-tray-monitor` gains a state-dependent notification-area icon and a fixed teal-filled executable icon.

## Impact

The change affects the WinForms tray host, the battery monitor's presentation callback, the Windows icon resources, and the tray tests. It uses the existing Windows power notifications and carries the reported external-power status through battery telemetry.
