# Design

## Context

`Vire.csproj` currently uses `Vire.ico` for both the executable icon and an embedded resource. `TrayApplicationContext` loads that resource once. `BatteryMonitor` accepts typed telemetry, posts updates to the UI thread, and publishes changed tooltip text. `SystemNotificationWindow` already refreshes that monitor on power-source changes, percentage changes, and resume. Periodic monitoring also picks up changes when a notification is missed.

## Goals / Non-Goals

**Goals**

- Update the icon and tooltip together from the monitor's accepted readings.
- Keep icon assignment on the UI thread and give each loaded icon a single owner.
- Use the same artwork at tray sizes and in the Windows executable.

**Non-Goals**

- Per-percent fill height, animation, and changes to runtime estimation or the monitoring cadence.

## Decisions

- **Bundle pre-rendered ICO variants.** Use the current vertical battery silhouette, rounded white edge, and dark inset across all variants. Center a dark bolt in the purple and teal tray fills, and a light bolt in the neutral interior for other confirmed external-power states. Use plain white and plain neutral tray variants for discharge and unconfirmed states, respectively. Keep the small frames for tray and DPI scaling. Use a separate plain teal `Vire.ico` with a 256 px frame for `ApplicationIcon`. Embedded ICOs permit pixel-level checks at 16 px and use the current build mechanism.
- **Carry external-power status with battery telemetry.** The Windows decoder already reads AC status and can distinguish an unknown value from a confirmed connection. Carry that value through even when battery presence or charging state is unavailable, provided the available sources agree on AC status. This allows a neutral icon with a bolt when only external power is known and uses the same sampling path as the tooltip.
- **Publish one presentation update.** Pass the formatted tooltip and a tray variant derived from typed telemetry through `BatteryMonitor`'s existing UI-thread callback. Cache and compare the presentation values so a variant change can reach the tray independently of tooltip text. `TrayApplicationContext` should assign `NotifyIcon.Icon` only when the variant changes. Parsing tooltip strings would couple color selection to status wording and percentage formatting.
- **Reuse the current event and lifecycle paths.** Initialize the tray with the plain neutral icon. Use the monitor's existing invalidation path to return to that variant when no reliable reading is available, including during resume or after a failed read. Cache the loaded icons for the lifetime of the tray and dispose them after `NotifyIcon`. Let WinForms restore the currently assigned icon when Explorer recreates the taskbar.

## Risks / Trade-offs

- Some laptops pause charging below 100%. Require a known 100% reading and inactive charging on external power for teal. A confirmed plugged-in battery with a lower or unknown percentage and inactive charging shows the neutral interior with the bolt.
- Vire can receive power and percentage notifications close together. Reuse the monitor's existing event coalescing and generation checks to avoid applying stale readings.
- The white fill could blend into the white edge and the bolt could lose definition at small sizes. Inspect the dark inset and the bolt silhouette in the 16 px frames on both Windows taskbar themes.

## Migration Plan

Ship the resources and tray changes in the normal Windows build. Rollback consists of restoring the prior build.
