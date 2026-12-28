# Battery Runtime Estimation

## Purpose

Provide an estimate of remaining operating time from current battery telemetry and recent discharge observations.

## ADDED Requirements

### Requirement: Validate system battery telemetry

Vire SHALL evaluate telemetry for the aggregate system battery. It SHALL preserve usable fields independently and suppress runtime estimates when battery presence or the current discharge state is unknown or inconsistent.

#### Scenario: Battery percentage is unknown

- **WHEN** Windows reports an unknown percentage and a valid discharge state
- **THEN** the percentage remains unknown and the runtime estimate can still use valid inputs

#### Scenario: Power status readings disagree

- **WHEN** current readings used for estimation disagree about battery presence or power state
- **THEN** Vire suppresses the estimate, retains any reliable status fields, and requests a fresh reading

#### Scenario: Multiple batteries are present

- **WHEN** Windows reports valid aggregate telemetry for a system with multiple batteries
- **THEN** Vire estimates runtime for the system using that aggregate

### Requirement: Select the best available runtime estimate

While discharging on battery power, Vire SHALL prefer a valid Windows runtime estimate, then compatible remaining capacity divided by a smoothed reported discharge rate, then an estimate derived from observed capacity consumption. It SHALL retain the source of each produced estimate.

#### Scenario: Windows supplies a valid estimate at launch

- **WHEN** the first reading confirms discharge on battery power and supplies a valid Windows estimate
- **THEN** Vire uses it without waiting for discharge history

#### Scenario: Compatible capacity and rate are available

- **WHEN** the Windows estimate is unavailable and remaining capacity and discharge rate are valid and use compatible units
- **THEN** Vire estimates runtime from capacity and the magnitude of the smoothed discharge rate

#### Scenario: Direct estimates are unavailable

- **WHEN** the Windows estimate and usable reported discharge rate are unavailable and recent capacity readings show a measurable net loss over sufficient elapsed time
- **THEN** Vire estimates runtime from current capacity and average observed consumption

### Requirement: Distinguish pending and unavailable runtime estimates

Vire SHALL distinguish an estimate pending sufficient valid discharge observations from one it cannot produce from the available telemetry. Unknown values, invalid rates, implausible durations, and stale results SHALL be excluded.

#### Scenario: Observation window is still filling

- **WHEN** valid capacity telemetry can support an observed estimate but the minimum time or detectable capacity drop has yet to be reached
- **THEN** Vire reports that the estimate is pending for a bounded observation period

#### Scenario: Capacity remains unchanged

- **WHEN** the observation period expires without a measurable net capacity loss and no other estimate is valid
- **THEN** Vire reports that runtime is unavailable and continues monitoring for usable data

#### Scenario: Capacity or rate cannot support a fallback

- **WHEN** only a battery percentage is available, or no usable capacity observations can be obtained, and no Windows estimate is valid
- **THEN** Vire reports that runtime is unavailable

### Requirement: Reset discharge history across discontinuities

Vire SHALL use elapsed monotonic time and keep only recent observations from continuous discharge. Power-state changes, suspend or resume, stale sample gaps, telemetry loss, and a material capacity discontinuity SHALL invalidate affected history and estimates.

#### Scenario: Resume after sleep or hibernation

- **WHEN** the notebook resumes or the monitor detects a stale sample gap
- **THEN** Vire clears prior history, obtains fresh telemetry, and excludes late results from before the reset

#### Scenario: Power source changes

- **WHEN** the notebook switches between external and battery power
- **THEN** Vire discards the previous discharge history and derives any new estimate from the current power state

#### Scenario: Reported capacity rises unexpectedly

- **WHEN** a material capacity increase occurs without a charging transition
- **THEN** Vire clears the observation window and starts a fresh one from valid readings
