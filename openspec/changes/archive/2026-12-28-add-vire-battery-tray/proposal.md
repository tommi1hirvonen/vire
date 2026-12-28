# Proposal

## Why

Some Windows 11 notebooks show a battery percentage without a remaining runtime estimate. Vire gives users an estimate at a glance from its own notification-area icon.

## What Changes

- Add a Windows 11 desktop utility that runs in the notification area and automatically refreshes battery percentage, power state, and estimated runtime while discharging.
- Prefer a valid Windows estimate and fall back to reported discharge rate or observed capacity consumption. Explain when an estimate is still being calculated or is unavailable.
- Show charging and connected-to-power states, including when charging has stopped below 100%. Defer time-to-full, percentage-based estimation, and launch at sign-in.
- Run locally as a standard user in a single desktop process. Keep estimation history in memory and collect no analytics or usage telemetry.

## Capabilities

### New Capabilities

- `battery-runtime-estimation` covers telemetry validation, estimate selection, and the lifetime of discharge observations.
- `battery-tray-monitor` covers the battery tooltip, background refresh, and desktop application lifecycle.

### Modified Capabilities

## Impact

- Introduces a .NET 11 Windows Forms host and a platform-independent C# estimation library. The existing `app.cs` is a reference for the Windows telemetry adapter.
- Uses the Windows Desktop Runtime and documented Windows power APIs. The application requires no network, external service, database, or elevated process.
