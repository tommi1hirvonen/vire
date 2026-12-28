# Tasks

## 1. Convert the deterministic suites

- [ ] 1.1 Configure both existing projects for xUnit v3 and VSTest. Verify package restore with the .NET 11 SDK and keep both projects in `Vire.slnx`.
- [ ] 1.2 Port the core assertions for telemetry values, estimate outcomes and precedence, reported-rate smoothing, and observation and history resets. Remove the core entry point and verify that `dotnet test tests/Vire.Core.Tests -c Release` discovers and passes the named cases.
- [ ] 1.3 Port the Windows native layout, telemetry decoding, and tooltip assertions. Port the monitor scenarios for startup, periodic refresh, unchanged text, event coalescing, in-flight reads, failures and retry, conflicts, suspend and resume, timeouts, and disposal. Verify the deterministic Windows cases pass, including repeated monitor runs, with no live battery or tray access.
- [ ] 1.4 Document the core and Windows `dotnet test` commands and their platform requirements. Verify the commands as written after the Windows entry point is removed.

## 2. Preserve the optional Windows workflows

- [ ] 2.1 Port the tray smoke check with its STA message loop, bounded waits, cancelled and confirmed session-end cases, suspend and resume, and Exit menu action. Document its trait filter and opt-in flag. Verify that a default run skips it. If an interactive Windows desktop is available, opt in and verify both exit paths.
- [ ] 2.2 Move live telemetry printing to `tools/Vire.BatteryDiagnostic`, using the existing adapter and internal visibility as needed. Document the command and verify on Windows that it prints one normalized reading from the host and exits. Cover unknown telemetry and no-battery cases with the migrated deterministic decoder tests.
- [ ] 2.3 Remove the Windows console entry point, obsolete README commands, and the linked `Check` helper after all callers have been ported. Verify that `ManualTimeProvider` retains its single-shot timer guard and that no project links the deleted helper.

## 3. Verify the complete migration

- [ ] 3.1 Compare the migrated cases with the original runners and smoke code for coverage parity. On Windows, run the Release solution build, `dotnet test Vire.slnx -c Release --list-tests`, and `dotnet test Vire.slnx -c Release`. Confirm that both suites are discovered, that deterministic tests pass, and that tray smoke is skipped by default.
- [ ] 3.2 Run `dotnet test tests/Vire.Core.Tests -c Release` on the available host. Verify that the core library and its test project both target plain `net11.0` and that the core test project's dependency graph has no Windows Desktop framework reference. Run the same command on a non-Windows host if one is available.
