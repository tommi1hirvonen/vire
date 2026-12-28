# Tasks

## 1. Windows icon resources

- [ ] 1.1 Produce purple, teal, and neutral tray ICOs with a centered bolt, plus plain white and plain neutral tray ICOs. Decode their frames and inspect bolt legibility and fill contrast at 16 px on light and dark backgrounds.
- [ ] 1.2 Embed the five tray resources and use a separate plain teal `Vire.ico` for `ApplicationIcon`. Build the Windows project and extract the executable's icon to verify the artwork.

## 2. Tray updates

- [ ] 2.1 Carry confirmed external-power status through Windows telemetry, including when battery status is unavailable. Extend decoder tests to verify that confirmed, unknown, and conflicting power readings remain distinguishable.
- [ ] 2.2 Publish the tooltip and selected tray variant together from `BatteryMonitor`. Cover active charging, full, discharge, paused charging, unknown percentage, no battery, and unavailable readings in the Windows tests. Verify bolt removal when external power is lost, correct recovery, and rejection of discarded reads.
- [ ] 2.3 Load and own the icon variants in `TrayApplicationContext`, assign the current icon on the UI thread, and dispose the resources after the tray icon. Extend the tray smoke test with simulated discharge and external-power transitions and verify that the tooltip, Exit action, and session shutdown still work.

## 3. Windows integration

- [ ] 3.1 Run `dotnet test Vire.slnx` and the opt-in tray smoke tests in an interactive Windows session. Verify that taskbar recreation restores the current variant, tooltip, and context menu.
