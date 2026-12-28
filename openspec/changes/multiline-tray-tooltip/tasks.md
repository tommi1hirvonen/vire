# Tasks

## 1. Tooltip formatting

- [x] 1.1 Replace the inline separators in `BatteryTooltip.Format` with single newline characters. Update `BatteryTooltipTests` to verify line order and omitted lines for discharge, charging, external power, unavailable telemetry, and no battery. Cover unknown percentage and pending or unavailable estimates. Keep the sub-minute and maximum-length checks, and run `dotnet test Vire.slnx -c Release`.

## 2. Windows hover verification

- [x] 2.1 On an interactive Windows 11 desktop, launch Vire and hover over the icon in the notification area and its overflow. Verify that Explorer renders each item on its own line without truncation. Check a discharging state with an estimate and a charging state with no estimate line. Record the Windows build and the result for both placements.
