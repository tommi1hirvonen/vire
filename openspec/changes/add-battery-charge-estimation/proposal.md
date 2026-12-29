# Proposal

## Why

Vire shows battery runtime while discharging, but the tray tooltip cannot tell someone charging their laptop when it will be full. Charging slows near full, so extrapolating the current rate can give an overly optimistic estimate.

## What Changes

- Estimate time to full from live aggregate battery readings using a model that accounts for the charging slowdown.
- Show an estimate such as `Estimated until full: 50 min` on the tray tooltip during active charging when the inputs support it. Clear the duration when charging pauses, the battery reaches 100%, or the inputs become unreliable.
- Use only recent observations held in memory. The estimate works on first use with suitable live readings and requires no recorded charge sessions or calibration run.

## Capabilities

### New Capabilities

- `battery-charge-estimation` provides a time-to-full estimate during active charging from current battery telemetry and recent observations.

### Modified Capabilities

- `battery-tray-monitor` shows charging estimates and their availability in the tooltip.

## Impact

- Vire.Core gains a charge estimator alongside the existing discharge estimator.
- The Windows app obtains charging telemetry and passes the result through its existing monitor and tray presentation.
- Core and Windows tests cover the model, telemetry, refreshes, and tooltip. The README describes the charging estimate.
