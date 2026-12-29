# Spec Delta

## ADDED Requirements

### Requirement: Indicate the current power state with the tray icon

Vire SHALL use a vertical battery icon with a rounded white outline and a narrow dark gap around any fill. The fill SHALL represent the current battery state. Vire SHALL center a simple lightning bolt inside the battery when active charging or external power is confirmed. The icon and tooltip SHALL reflect the same current reading.

#### Scenario: Battery is actively charging
- **WHEN** the current battery reading confirms active charging
- **THEN** the tray icon shows a light-purple fill with a lightning bolt even when the percentage is unknown or reports 100%

#### Scenario: Battery is full on external power
- **WHEN** the battery is connected to external power, reports 100%, and is no longer actively charging
- **THEN** the tray icon shows a teal fill with a lightning bolt

#### Scenario: Battery is discharging
- **WHEN** the current battery reading confirms discharge
- **THEN** the tray icon shows a plain white fill regardless of percentage

#### Scenario: External power is confirmed without a defined fill state
- **WHEN** external power is confirmed and the battery is paused below 100%, has no known charge percentage while idle, is absent, or its charging state is unknown
- **THEN** the tray icon shows a contrasting lightning bolt centered on the neutral dark interior

#### Scenario: Neither battery state nor external power can be confirmed
- **WHEN** no battery is present or its state is unavailable, and external power is absent or unconfirmed
- **THEN** the tray icon shows the battery outline with a neutral dark interior

#### Scenario: Battery state changes while Vire runs
- **WHEN** a refresh at launch, after a power or battery event, on resume, or during periodic monitoring determines the current battery state
- **THEN** the tray icon shows the corresponding variant without a restart

#### Scenario: Explorer recreates the taskbar
- **WHEN** Explorer recreates the taskbar while Vire is running
- **THEN** the restored notification-area icon displays the current variant

### Requirement: Use a fixed teal executable icon

Vire SHALL embed the plain teal-filled vertical battery artwork as its Windows executable icon.

#### Scenario: Windows displays the executable icon
- **WHEN** Windows displays the icon embedded in the Vire executable
- **THEN** it shows the plain teal-filled battery regardless of the host's current battery state
