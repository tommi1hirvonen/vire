# Design

## Context

The repository contains a standalone `app.cs` diagnostic that reads `CallNtPowerInformation(SystemBatteryState)` every five seconds. It illustrates the signed rate and native runtime fields. The desktop app needs a power-state check before using either as a discharge estimate, independent validation of telemetry fields, and a refresh policy suited to background use.

## Goals / Non-Goals

- **Goals** — keep the estimator testable without Windows, bound sampling and memory use, and keep the tooltip accurate across power and shell transitions.
- **Non-Goals** — per-pack tracking, persisted battery history, statistical confidence scoring, and a dedicated settings window for the initial release.

## Decisions

### Separate the estimator from the Windows host

Use C# 15 and .NET 11. The `net11.0` library owns immutable telemetry and estimation values. Use a closed hierarchy with sealed cases for power states and a union for available, pending, and unavailable estimates. Treat default union values defensively at boundaries. Keep estimate source with the duration in the available case. The `net11.0-windows` executable owns the telemetry adapter, polling schedule, and Windows Forms presentation. A single Windows-targeted project would tie estimator tests to the desktop target. A separate Windows interop project can wait until there is another consumer.

### Use documented system-level telemetry

Read `GetSystemPowerStatus` for battery percentage, AC status, charging flags, and `BatteryLifeTime`. Query `CallNtPowerInformation(SystemBatteryState)` with source-generated P/Invoke when basic state needs clarification or the primary runtime estimate is missing or invalid while on battery. Use its discharge flags, `EstimatedTime`, remaining capacity, and current rate. Treat these calls as separate reads. Contradictions in presence or power direction trigger one coalesced recheck, then normal retry scheduling if the contradiction persists.

Decode unknown flags before testing bit masks, and decode sentinel values before conversions and arithmetic. Guard the signed rate against the unknown-rate pattern, zero, and direction mismatches. Derive percentage only from the Windows percentage field. `MaxCapacity` is documented as design capacity and is useful only as a hint that the aggregate may have changed. Use the Windows composite battery view. Per-device IOCTL enumeration adds discovery, identity, and unit handling. A WinRT battery report would add a Windows SDK projection for fields this release can read through Win32. [System power status](https://learn.microsoft.com/en-us/windows/win32/api/winbase/ns-winbase-system_power_status), [System battery state](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-system_battery_state), [Windows battery management](https://learn.microsoft.com/en-us/windows-hardware/drivers/battery/overview-of-system-battery-management)

### Prefer native runtime and smooth only the reported-rate fallback

Consider native runtime only during a coherent discharge state. Try `BatteryLifeTime` first and `EstimatedTime` second. Use validated capacity divided by a time-aware exponential average of discharge-rate magnitude when no native estimate is valid. Seed the average with the first usable rate. Expire the smoothed rate when the current rate is invalid, and seed it again after a gap. Estimate from net capacity loss divided by elapsed hours when a suitable observed window is available. Maintain that window whenever valid fallback samples arrive, including while a reported rate is usable.

Start hardware trials with a two-minute smoothing time constant and a five-minute observation window. Require at least two minutes of observations and a capacity drop large enough to give a usable slope at the device's reporting granularity. Expire the pending state at the end of one observation window when there is no measurable loss. Continue collecting current observations so the fallback can recover. Use `TimeProvider` timestamps for elapsed time. Reject invalid or implausible inputs and results before creating a duration. Clear the observation window across power transitions, telemetry loss, stale gaps, and material capacity jumps. A simple windowed slope handles plateaus without per-sample division or a regression fit. Estimate provenance belongs in the model and optional local troubleshooting output.

### Keep the host responsive and let Windows idle

Run an STA message loop with a Windows Forms `ApplicationContext` and no main form. Use `NotifyIcon` for shell hover text, `ContextMenuStrip` for Exit, and a hidden top-level window for power and session messages. WinForms already re-registers the icon on taskbar recreation and lets a later release open a settings form from the same host. Direct shell interop would require implementing and maintaining that lifecycle explicitly. Keep the tooltip within 127 characters and verify it both in the tray and its overflow. [Application.Run](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.application.run), [NotifyIcon implementation](https://source.dot.net/System.Windows.Forms/System/Windows/Forms/NotifyIcon.cs.html), [Tooltip limit](https://learn.microsoft.com/en-us/dotnet/core/compatibility/windows-forms/6.0/notifyicon-text-max-text-length-increased)

Refresh on launch, power-source or battery changes, and resume. Begin trials with a 45-second discharge timer and a two-minute check on external power or when state is unavailable. Reset history after an on-battery sample gap greater than three planned intervals. Handle suspend promptly and invalidate history on automatic resume. On an unattended wake, defer activity until the session becomes active or normal sampling resumes. Coalesce event bursts, allow one read in flight, and apply tooltip updates on the UI thread only when the rendered text changes. Ignore results made obsolete by a newer power transition or exit. Use a session-local named mutex and share cleanup across tray Exit and confirmed session end. [Power notifications](https://learn.microsoft.com/en-us/windows/win32/power/power-setting-guids), [Resume behavior](https://learn.microsoft.com/en-us/windows/win32/power/system-wake-up-events)

## Risks / Trade-offs

- **Firmware quality varies.** Validate the three estimation paths with deterministic inputs and compare idle and increased-load behavior on physical notebooks. Tune cadence, observation thresholds, and plausibility limits from measured traces.
- **Aggregate changes can look like consumption.** Reset on detectable capacity and power discontinuities. Pack changes that leave no visible discontinuity are a limitation of the aggregate interface.
- **Explorer controls tooltip presentation.** Verify standard hover behavior and use a compact single-line format if line breaks render inconsistently.
- **Runtime deployment affects download size.** Use a framework-dependent build for machines with the .NET 11 Desktop Runtime and verify a self-contained offline build for machines without it.

## Migration Plan

This is the first desktop release. Package the application for manual launch. Users can exit Vire from the tray and remove the published application files. There is no stored battery history to migrate.
