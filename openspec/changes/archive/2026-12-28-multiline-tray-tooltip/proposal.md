# Proposal

## Why

The tray tooltip puts the app name, percentage, power status, and runtime estimate on one line. Separate lines make the information easier to scan on hover.

## What Changes

- Replace the inline separators with line breaks. Show the app name first, then the battery percentage when known, the power status, and the estimate line when discharging.
- Omit absent items so the tooltip has no blank lines.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `battery-tray-monitor` gains a multiline layout in the **Show battery status on hover** requirement.

## Impact

The change affects the Windows tray tooltip formatter and its tests. Verification includes hovering over the icon in the Windows 11 notification area and its overflow.
