# battery-charge-estimation Specification

## Purpose

Provide a time-to-full estimate during active charging using live aggregate battery readings and recent observations held in memory.

## Requirements

### Requirement: Estimate time to full from live battery readings
Vire SHALL estimate time to full during confirmed active charging below full using valid aggregate battery readings. The estimate SHALL account for the expected decline in charge rate near full and use the measured rate at the current charge level. The estimate SHALL work without calibration sessions or saved measurements.

#### Scenario: Launch with usable charge readings
- **WHEN** the first reading confirms charging and supplies compatible remaining energy, current full-charge capacity, and a valid positive charge rate
- **THEN** Vire provides an estimate without waiting for earlier observations

#### Scenario: Charging is already in the slower part of the charge cycle
- **WHEN** estimation begins at a high charge level with a valid positive rate
- **THEN** Vire uses that rate as the rate at the current charge level and accounts for the remaining slowdown

#### Scenario: A reported charging rate is missing
- **WHEN** compatible capacity samples from continuous charging show measurable energy gain over sufficient elapsed time
- **THEN** Vire uses the observed gain to estimate the current charging rate and accounts for the remaining slowdown

#### Scenario: The battery percentage is unknown
- **WHEN** Windows reports an unknown percentage and valid capacity readings establish that the actively charging battery is below full
- **THEN** Vire can estimate time to full using those capacity readings and a usable charging rate

### Requirement: Distinguish pending and unavailable charging estimates
Vire SHALL distinguish an estimate pending sufficient observations from an estimate unavailable with current readings. Vire SHALL exclude incompatible capacities, invalid rates, implausible durations, and stale results.

#### Scenario: The observation window is filling
- **WHEN** capacity readings can support an observed rate but there is insufficient elapsed time or measurable gain
- **THEN** Vire reports the estimate as pending for a bounded period

#### Scenario: The estimate cannot be produced
- **WHEN** compatible capacities are missing or the observation period expires without a usable rate
- **THEN** Vire reports the estimate as unavailable and continues monitoring

### Requirement: Invalidate charging estimates across discontinuities
Vire SHALL keep only recent observations from continuous charging in memory and measure elapsed time with a monotonic clock. Power-source changes, charging pauses, full charge, suspend or resume, stale sample gaps, unreliable telemetry, and material capacity discontinuities SHALL invalidate affected observations and estimates.

#### Scenario: The battery stops gaining charge
- **WHEN** the current battery reading confirms charging is inactive or the battery has reached 100%
- **THEN** Vire clears the charging estimate

#### Scenario: A prior reading completes after a reset
- **WHEN** a telemetry read that started before a power-source change or suspend completes after that transition
- **THEN** Vire ignores the old result and builds the next estimate from fresh readings

#### Scenario: Vire restarts during charging
- **WHEN** Vire restarts
- **THEN** it starts estimation from current telemetry with an empty observation history
