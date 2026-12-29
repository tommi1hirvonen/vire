# Battery Tray Monitoring

## Purpose

Make current battery status and estimated runtime available from the Windows notification area with minimal background activity.

## Requirements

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

### Requirement: Refresh automatically while Windows is awake
Vire SHALL refresh on launch, power changes, and resume. It SHALL also refresh at a low periodic cadence while awake and avoid requesting that Windows remain awake or wake to sample.

#### Scenario: Workload changes without a power-state event
- **WHEN** the notebook stays on battery and no battery event arrives
- **THEN** periodic refreshes update the tooltip as the estimate changes

#### Scenario: A telemetry read fails
- **WHEN** a refresh cannot obtain reliable telemetry
- **THEN** the tooltip removes the stale duration and Vire retries automatically
- **AND** a successful later refresh restores the valid information

### Requirement: Manage the notification-area lifecycle
Vire SHALL run a single instance per interactive Windows session, restore its icon after Explorer recreates the taskbar, and release monitoring and tray resources on Exit, confirmed logoff, or shutdown.

#### Scenario: A second copy is launched
- **WHEN** Vire is launched again in the same interactive session
- **THEN** only one monitor and one icon remain active

#### Scenario: Explorer restarts
- **WHEN** Explorer recreates the taskbar while Vire is running
- **THEN** the icon returns with the current tooltip and context menu

#### Scenario: The tray app exits
- **WHEN** the user selects Exit from its context menu or Windows confirms the end of the session
- **THEN** Vire removes the icon, stops monitoring, and exits without delaying session shutdown

### Requirement: Operate locally as a standard user
Vire SHALL run in one unprivileged user process, keep its observation history in memory, and work offline without collecting analytics or usage telemetry.

#### Scenario: Launch offline without elevation
- **WHEN** a standard user launches Vire with its runtime available and the network disconnected
- **THEN** the tray icon and battery monitoring operate without an elevation prompt or network request

### Requirement: Indicate the current power state with the tray icon

Vire SHALL use a vertical battery icon with a rounded outline and a narrow contrasting inset around any fill. The fill SHALL represent the current battery state. Vire SHALL center a simple lightning bolt inside the battery when active charging or external power is confirmed. The icon and tooltip SHALL reflect the same current reading.

#### Scenario: Battery is actively charging
- **WHEN** the current battery reading confirms active charging
- **THEN** the tray icon shows a light-purple fill with a lightning bolt even when the percentage is unknown or reports 100%

#### Scenario: Battery is full on external power
- **WHEN** the battery is connected to external power, reports 100%, and is no longer actively charging
- **THEN** the tray icon shows a teal fill with a lightning bolt

#### Scenario: Battery is discharging
- **WHEN** the current battery reading confirms discharge
- **THEN** the tray icon shows a plain fill in the outline color regardless of percentage

#### Scenario: External power is confirmed without a defined fill state
- **WHEN** external power is confirmed and the battery is paused below 100%, has no known charge percentage while idle, is absent, or its charging state is unknown
- **THEN** the tray icon shows a contrasting lightning bolt centered on the neutral interior for the current palette

#### Scenario: Neither battery state nor external power can be confirmed
- **WHEN** no battery is present or its state is unavailable, and external power is absent or unconfirmed
- **THEN** the tray icon shows the battery outline with the neutral interior for the current palette

#### Scenario: Battery state changes while Vire runs
- **WHEN** a refresh at launch, after a power or battery event, on resume, or during periodic monitoring determines the current battery state
- **THEN** the tray icon shows the corresponding variant in the current palette without a restart

#### Scenario: Explorer recreates the taskbar
- **WHEN** Explorer recreates the taskbar while Vire is running
- **THEN** the restored notification-area icon displays the current battery state and Windows mode palette

### Requirement: Use a fixed teal executable icon

Vire SHALL embed the plain teal-filled vertical battery artwork as its Windows executable icon.

#### Scenario: Windows displays the executable icon
- **WHEN** Windows displays the icon embedded in the Vire executable
- **THEN** it shows the plain teal-filled battery regardless of the host's current battery state

### Requirement: Match the tray icon palette to Windows mode

Vire SHALL choose a tray palette for every battery state based on Windows mode at launch and while running. The palette SHALL remain independent of the default app mode.

#### Scenario: Windows mode is Light
- **WHEN** the default Windows mode is Light, including when the default app mode is Dark
- **THEN** the icon uses a near-black outline, a white inset around filled states, and a light neutral interior with a dark bolt where applicable

#### Scenario: Windows mode is Dark
- **WHEN** the default Windows mode is Dark, including when the default app mode is Light
- **THEN** the icon uses the existing white outline, dark inset around filled states, and dark neutral interior with a light bolt where applicable

#### Scenario: Windows mode changes while Vire runs
- **WHEN** Windows mode changes with the current battery state already displayed
- **THEN** Vire displays the new palette for that state without waiting for another battery reading or a restart
- **AND** the theme change leaves the tooltip text intact

#### Scenario: Only the app mode changes
- **WHEN** the default app mode changes and Windows mode stays the same
- **THEN** the tray icon keeps the palette for the current Windows mode

#### Scenario: Windows mode cannot be read at launch
- **WHEN** Vire launches and has no readable Windows mode setting
- **THEN** Vire displays the Dark-taskbar palette until it can determine Windows mode
