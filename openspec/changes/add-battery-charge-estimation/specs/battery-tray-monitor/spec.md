# Battery Tray Monitoring

## MODIFIED Requirements

### Requirement: Show battery status on hover
Vire SHALL register a notification-area icon without opening a main window. The tooltip SHALL show the app name, known battery percentage, power status, and applicable discharge or charging estimate or its availability in that order, each on a separate line. Durations SHALL use hours and minutes and be labeled as estimates. The tooltip SHALL omit inapplicable lines without leaving blank lines.

#### Scenario: Battery is discharging with an estimate
- **WHEN** the user hovers over the icon while a discharge estimate is valid
- **THEN** the tooltip shows the app name, known battery percentage, discharging state, and estimated time remaining on separate lines in that order
- **AND** a valid positive estimate below one minute is shown as under one minute

#### Scenario: Battery is charging
- **WHEN** the user hovers over the icon while the battery is charging below full with a valid estimate
- **THEN** the tooltip shows the app name, any known percentage, and the charging state on separate lines followed by an estimate such as `Estimated until full: 50 min`
- **AND** a valid positive estimate below one minute is shown as `Estimated until full: under 1 min`

#### Scenario: Charging estimate is pending or unavailable
- **WHEN** the user hovers while the battery is charging below full and the estimate is pending or unavailable
- **THEN** the tooltip distinguishes those states with `Estimating time to full…` or `Time to full unavailable` without showing a stale duration

#### Scenario: External power is connected and charging is inactive
- **WHEN** the user hovers over the icon while connected to external power without charging
- **THEN** the tooltip identifies external power and shows any known percentage, including below 100%
- **AND** the tooltip omits the charging estimate line

#### Scenario: The battery reports 100%
- **WHEN** the user hovers over the icon while the battery reports 100% on external power
- **THEN** the tooltip omits the charging estimate line even if active charging is still reported

#### Scenario: Estimate is pending or unavailable
- **WHEN** the user hovers while the battery is discharging and the estimate is pending or unavailable
- **THEN** the tooltip distinguishes those states on the estimate line without showing a stale duration

#### Scenario: Battery or telemetry is unavailable
- **WHEN** Windows reports that no battery is present or Vire cannot determine the current battery state
- **THEN** the tooltip distinguishes confirmed battery absence from unavailable battery information
- **AND** the tooltip omits the percentage line when no battery is present

#### Scenario: Battery percentage is unknown
- **WHEN** the user hovers over the icon while an estimate is valid and the battery percentage is unknown
- **THEN** the tooltip shows the app name, power status, and the applicable estimate on three consecutive lines
