# Tasks

## 1. Project structure and domain

- [x] 1.1 Create the solution with a plain `net11.0` library and a `net11.0-windows` Windows Forms executable. Verify the solution builds with the .NET 11 SDK and the core references no Windows desktop framework.
- [x] 1.2 Model immutable battery telemetry and power states with a closed hierarchy. Model estimate outcomes with a C# 15 union and retain the source on valid estimates. Verify handling of missing fields, invalid units or values, and default union values with deterministic tests.

## 2. Windows telemetry and runtime estimation

- [x] 2.1 Implement the `GetSystemPowerStatus` and `CallNtPowerInformation(SystemBatteryState)` adapter. Verify native layouts and test decoding of unknown flags, missing percentage, unknown time and capacity, signed rate sentinels, API failures, and inconsistent power readings.
- [x] 2.2 Implement source precedence and the reported-rate fallback with time-aware smoothing. Test valid native estimates, immediate fallback from a usable rate, irregular sample intervals, zero and invalid rates, and sub-minute results.
- [x] 2.3 Implement the bounded observed-capacity fallback using monotonic timestamps. Test pending and unavailable outcomes, stable and changing load, plateaus, material capacity increases, stale readings, and resets across telemetry loss and power changes.

## 3. Tray host and monitoring lifecycle

- [x] 3.1 Add the windowless STA application context, session-local mutex, tray icon, tooltip formatter, and Exit menu. Check all tooltip states and length limits, then launch twice and verify a single icon and a working Exit action.
- [x] 3.2 Add power and session notifications, coalesced refresh, and adaptive polling. Use a controllable clock and telemetry source to verify launch refresh, periodic refresh without a Windows event, retry after failure, one in-flight read, rejection of stale results after transitions, and no UI update for unchanged text.
- [x] 3.3 Integrate suspend, resume, and confirmed session-end cleanup. On Windows 11 verify icon recovery after Explorer restart, immediate invalidation of pre-suspend estimates, fresh readings after resume, and resource cleanup on Exit and logoff or shutdown.

## 4. Release build and hardware verification

- [x] 4.1 Document how to build, publish, and launch the app. Produce a framework-dependent and a self-contained publish for the initial Windows architecture. Verify both from a standard-user session with the network disconnected and verify the self-contained build on a machine without the target desktop runtime.
- [x] 4.2 Run the published app on physical Windows 11 notebooks under steady and changing load, AC transitions, charging, and sleep or hibernation. Check sampling frequency and background CPU activity, record estimate response and stability, and tune the provisional thresholds if the readings justify it.
- [x] 4.3 Check the fallback behavior on hardware where native runtime is missing, and check charge-limited or multi-battery hardware where available. Exercise unavailable telemetry and all estimate sources with deterministic samples regardless of hardware coverage. Record which hardware cases were verified and which still lack coverage.

## Verification in the development session

- The Release solution build and both deterministic check suites passed. The Windows message-loop smoke test confirmed that the Exit item ends the loop, simulated suspend clears the tooltip estimate, simulated resume refreshes it, a cancelled session-end request leaves monitoring active, and a confirmed session-end message destroys the monitoring window. An actual Explorer restart and session logoff or shutdown remain to be checked.
- Both x64 packages launched under a standard user. The self-contained package loaded its bundled CLR when pointed at an empty runtime directory. The framework-dependent package failed to start against that same empty directory, as expected. A disconnected-session run and a run on a separate machine without the Desktop Runtime remain to be checked.
- The development host reported external power at 100%. A 125-second AC idle trial recorded no increase at the resolution of the process CPU counter and a 46.9 MiB working set. Physical discharge and changing-load results are recorded below.
- Deterministic checks exercised all estimate sources, telemetry loss, and conflicts. They passed again during the notebook trial.

## Physical notebook verification

- Both Windows APIs left native runtime unavailable during discharge. The published code used the reported-rate fallback. At 93%, 87.71 Wh remaining and 30.928 W produced an initial estimate of 2 h 50 min. After about two minutes, the reported-rate estimate was 161.6 minutes. Feeding those same physical capacity samples into the estimator with reported rate deliberately omitted produced 162.7 minutes from observed consumption. This was an estimate comparison without a full discharge run.
- Windows exposed one active battery device interface. Multi-battery and charge-limited hardware were unavailable for this run.
- During the bounded workload, consecutive reported-rate estimates fell from about 164 to 158 minutes as rate readings rose from 32.5 to 33.5 W. At the six-minute mark the reported-rate estimate was about 148 minutes. Periodic samples arrived about 45 seconds apart, with additional reads on battery percentage changes. The instrumented monitor used about 0.33 seconds of process CPU over a little more than five minutes after startup. The capacity-only replay ranged from 127 to 163 minutes after its first result. Keep the provisional thresholds pending more traces from devices that lack a usable rate.
- The notebook reports S0 Modern Standby and hibernation support. The notification window now opts in to suspend/resume notifications and unregisters at exit. The rebuilt Release suite and simulated lifecycle checks passed. [Windows desktop standby guidance](https://learn.microsoft.com/en-us/windows/win32/w8cookbook/desktop-activity-moderator)
- After the cable was reconnected, Windows reported charging at 88%. In the published tray host, replaying the last physical discharge sample and sending a power-source message cleared the discharge duration immediately. A fresh live reading then produced `Vire • 88% • Charging`. The suspend/resume registration succeeded on this notebook. The cable had already been reconnected when this check started, so the real notification delivery and delay across the physical transition still need a live check.

## Interactive verification checklist

Tasks 3.3, 4.1, and 4.2 were closed at the user's direction. The verification notes above record the observed results.

Use the current x64 packages in `artifacts/win-x64-standalone` and `artifacts/win-x64-framework`. Keep each executable with the rest of its published folder. Start with one copy of Vire.

1. **Power transition and wake.** With Vire running on the notebook, unplug power and hover over the icon once a discharge estimate appears. Choose **Start → Power → Sleep**, reconnect the cable while asleep, then wake the notebook. Reopen the tooltip and record how quickly it shows **Charging** or **Connected to power** with the Windows battery percentage. The prior discharge duration should be gone. Unplug once more while awake and confirm a fresh discharge estimate returns.
2. **Explorer and session end.** In Task Manager, restart **Windows Explorer** while Vire is running. Look in both the tray and its overflow. The icon should return with a working tooltip and context menu. Select **Exit** and confirm the icon disappears. Relaunch Vire, save your work, and sign out. Windows should sign out normally. After signing in, launch Vire manually and confirm there is one working icon.
3. **Offline on the notebook.** Exit Vire, disconnect Wi-Fi and any wired network, and use a standard account. Launch `Vire.exe` from the framework-dependent folder and confirm the tooltip works without an elevation prompt. Exit from its menu and repeat with the self-contained folder before reconnecting.
4. **Clean machine or VM.** Copy the entire self-contained folder to an x64 Windows 11 PC or VM without the .NET 11 Desktop Runtime. Check `dotnet --list-runtimes` for the absence of `Microsoft.WindowsDesktop.App 11.x`. A missing `dotnet` command is also fine on a clean machine. Launch Vire under a standard account. On a VM with no battery, the expected tooltip is **No battery detected**.
