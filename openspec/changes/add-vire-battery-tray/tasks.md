# Tasks

## 1. Project structure and domain

- [ ] 1.1 Create the solution with a plain `net11.0` library and a `net11.0-windows` Windows Forms executable. Verify the solution builds with the .NET 11 SDK and the core references no Windows desktop framework.
- [ ] 1.2 Model immutable battery telemetry and power states with a closed hierarchy. Model estimate outcomes with a C# 15 union and retain the source on valid estimates. Verify handling of missing fields, invalid units or values, and default union values with deterministic tests.

## 2. Windows telemetry and runtime estimation

- [ ] 2.1 Implement the `GetSystemPowerStatus` and `CallNtPowerInformation(SystemBatteryState)` adapter. Verify native layouts and test decoding of unknown flags, missing percentage, unknown time and capacity, signed rate sentinels, API failures, and inconsistent power readings.
- [ ] 2.2 Implement source precedence and the reported-rate fallback with time-aware smoothing. Test valid native estimates, immediate fallback from a usable rate, irregular sample intervals, zero and invalid rates, and sub-minute results.
- [ ] 2.3 Implement the bounded observed-capacity fallback using monotonic timestamps. Test pending and unavailable outcomes, stable and changing load, plateaus, material capacity increases, stale readings, and resets across telemetry loss and power changes.

## 3. Tray host and monitoring lifecycle

- [ ] 3.1 Add the windowless STA application context, session-local mutex, tray icon, tooltip formatter, and Exit menu. Check all tooltip states and length limits, then launch twice and verify a single icon and a working Exit action.
- [ ] 3.2 Add power and session notifications, coalesced refresh, and adaptive polling. Use a controllable clock and telemetry source to verify launch refresh, periodic refresh without a Windows event, retry after failure, one in-flight read, rejection of stale results after transitions, and no UI update for unchanged text.
- [ ] 3.3 Integrate suspend, resume, and confirmed session-end cleanup. On Windows 11 verify icon recovery after Explorer restart, immediate invalidation of pre-suspend estimates, fresh readings after resume, and resource cleanup on Exit and logoff or shutdown.

## 4. Release build and hardware verification

- [ ] 4.1 Document how to build, publish, and launch the app. Produce a framework-dependent and a self-contained publish for the initial Windows architecture. Verify both from a standard-user session with the network disconnected and verify the self-contained build on a machine without the target desktop runtime.
- [ ] 4.2 Run the published app on physical Windows 11 notebooks under steady and changing load, AC transitions, charging, and sleep or hibernation. Check sampling frequency and background CPU activity, record estimate response and stability, and tune the provisional thresholds if the readings justify it.
- [ ] 4.3 Check the fallback behavior on hardware where native runtime is missing, and check charge-limited or multi-battery hardware where available. Exercise unavailable telemetry and all estimate sources with deterministic samples regardless of hardware coverage. Record which hardware cases were verified and which still lack coverage.
