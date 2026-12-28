# Spec Delta

## MODIFIED Requirements

### Requirement: Show battery status on hover
Vire SHALL register a notification-area icon without opening a main window. Its tooltip SHALL show battery percentage when known, identify the current power state, and label any remaining runtime as an estimate in hours and minutes. The tooltip SHALL display the app name, known battery percentage, power status, and discharge estimate or its availability status in that order, each on a separate line. It SHALL omit inapplicable lines without leaving blank lines.

#### Scenario: Battery is discharging with an estimate
- **WHEN** the user hovers over the icon while a discharge estimate is valid
- **THEN** the tooltip shows the app name, known battery percentage, discharging state, and estimated time remaining on separate lines in that order
- **AND** a valid positive estimate below one minute is shown as under one minute

#### Scenario: Battery is charging
- **WHEN** the user hovers over the icon while the battery is charging
- **THEN** the tooltip shows the app name, any known percentage, and the charging state on separate lines without a runtime or time-to-full value

#### Scenario: External power is connected and charging is inactive
- **WHEN** the user hovers over the icon while connected to external power without charging
- **THEN** the tooltip identifies external power and shows any known percentage, including below 100%

#### Scenario: Estimate is pending or unavailable
- **WHEN** the user hovers while the battery is discharging and the estimate is pending or unavailable
- **THEN** the tooltip distinguishes those states on the estimate line without showing a stale duration

#### Scenario: Battery or telemetry is unavailable
- **WHEN** Windows reports that no battery is present or Vire cannot determine the current battery state
- **THEN** the tooltip distinguishes confirmed battery absence from unavailable battery information
- **AND** the tooltip omits the percentage line when no battery is present

#### Scenario: Battery percentage is unknown
- **WHEN** the user hovers over the icon while the battery is discharging with a valid estimate and an unknown percentage
- **THEN** the tooltip shows the app name, discharging state, and estimated time remaining on three consecutive lines
