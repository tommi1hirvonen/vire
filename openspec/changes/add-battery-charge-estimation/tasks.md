# Tasks

## 1. Charging telemetry

- [ ] 1.1 Add normalized charge rate and current full-charge capacity separate from discharge telemetry and design capacity. Verify that existing discharge tests pass and that the charging values reject invalid inputs.
- [ ] 1.2 Read the Windows aggregate battery report on the existing worker for charging samples. Verify the Windows desktop build and test reported and missing rates, incompatible capacities, report failure, and state conflicts while preserving reliable status.

## 2. Charge estimation

- [ ] 2.1 Implement the live-rate taper model in Vire.Core. Use synthetic tests for an estimate on the first reading, starting mid-taper, an unknown display percentage, and the 60 Wh example in the design.
- [ ] 2.2 Add charge-rate smoothing and the observed energy-gain fallback using bounded, monotonic in-memory observations. Test pending and unavailable results, stalled charging, rejected durations, stale gaps, and resets after capacity or charging-state changes.

## 3. Monitor and tray tooltip

- [ ] 3.1 Connect the charge estimator to the monitor. Test updates on periodic refresh and power events, clearing the estimate at pause, full charge, unplug, and telemetry failure, and rejecting older reads across timeout and suspend or resume.
- [ ] 3.2 Render `Estimated until full:` with the existing duration format and add the pending and unavailable messages. Test exact tooltip text, unknown percentage, sub-minute values, the tray text length limit, and existing discharge behavior.
- [ ] 3.3 Update the README to describe the charging tooltip and when a duration is available. Check the wording against the tray spec.

## 4. Integration verification

- [ ] 4.1 Run `dotnet build Vire.slnx -c Release` and `dotnet test Vire.slnx -c Release` on Windows. Verify the tray flow with synthetic charging samples so the check can complete without a physical charge cycle.
