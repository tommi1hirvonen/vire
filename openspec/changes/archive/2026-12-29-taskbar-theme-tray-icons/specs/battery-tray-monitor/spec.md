# Spec Delta

## MODIFIED Requirements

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

## ADDED Requirements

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
