# Design

## Context

[The proposal](proposal.md) covers the motivation. Today, `WindowsBatteryTelemetry` normally skips the detailed read while charging and returns only percentage and power state. `BatteryMonitor` already handles power notifications, periodic reads, timeout invalidation, and suspend and resume. `RuntimeEstimator` handles discharge only.

## Design boundaries

Keep the charge calculation in Vire.Core and keep Windows-specific reads in the app. Use a single compatible set of aggregate capacity and rate readings for charge estimation. Preserve the existing discharge path, icon selection, and low-frequency monitoring.

## Decisions

### Read aggregate charging telemetry

Use the existing Windows power status path to establish battery presence, external power, and charging state. On the existing telemetry worker, obtain current full-charge capacity, remaining capacity, and signed charge rate from the same `Windows.Devices.Power.Battery.AggregateBattery.GetReport()` report. Use Windows SDK targeting to access the API and verify the standard-user desktop build. Keep the primary status if the optional report fails. A contradictory status should suppress the estimate and use the monitor's existing conflict retry.

Keep full-charge capacity separate from design capacity in the normalized data. Accept capacity readings only when they use compatible units and describe the same battery aggregate. Accept only usable positive net charging rates. Treat missing fields independently so compatible capacities can still support an observed rate. Microsoft documents `SYSTEM_BATTERY_STATE.MaxCapacity` as when-new capacity and `EstimatedTime` as battery runtime. WMI's `TimeToFullCharge` has unverified availability on this machine. [Aggregate battery report](https://learn.microsoft.com/en-us/windows/uwp/devices-sensors/get-battery-info) · [System battery state](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-system_battery_state) · [WMI battery properties](https://learn.microsoft.com/en-us/windows/win32/cimwin32prov/win32-battery)

### Anchor a piecewise charge curve to the live rate

Use remaining capacity divided by current full-charge capacity as the current charge fraction. Use a reported 100% as a completion signal even if the derived fraction is lower. Prefer a smoothed positive reported rate. When it is missing, use the change in remaining energy divided by elapsed time over a recent window with measurable gain.

Start with a relative rate factor of 1 through 80% charge, decreasing linearly to 0.2 at 100%. These values are initial model assumptions. Scale the entire remaining curve by dividing the measured rate by the factor at the current charge fraction. Compute the duration by summing future energy increments divided by their predicted net charge rates, or by integrating the equivalent piecewise curve. The nonzero endpoint keeps the estimate finite. With a 60 Wh battery at 90% and a 12 W measured rate, the continuous model yields about 49 minutes. A constant-rate calculation yields 30 minutes in the same example.

Keep a bounded observation window timed with `TimeProvider`. Recompute on accepted samples. Use pending while compatible capacity readings can still establish a rate within the observation period. Use unavailable when the period expires or the inputs cannot support a calculation. Exclude stale samples and reset observation state for the discontinuities in the charge spec. A valid initial reported rate supports an estimate on the first reading.

### Use the existing monitor and tooltip

Give the monitor a charge estimator alongside its runtime estimator. Reuse its in-flight read handling and invalidation on source changes, timeouts, suspend, and resume. Use the existing two-minute periodic cadence for charging and refresh promptly on power events. Pass the estimate through tray presentation and reuse the duration format with `Estimated until full:` while the battery is actively charging below full. On inactive charging or reported 100%, omit the charging estimate line and display the current power status.

## Risks / Trade-offs

- **The taper varies by battery, workload, and charger.** Re-anchor to recent observations as conditions change. Treat the initial taper parameters as heuristics and check the calculation with synthetic cases.
- **A charge limit can stop charging below 100%.** Clear the ETA as soon as charging is inactive. The available readings establish the current charge state, so they cannot predict when a limit will be lifted.
- **Windows may omit compatible capacities or report a stale rate.** Suppress unreliable durations, preserve any reliable status, and retry through the normal refresh loop.
