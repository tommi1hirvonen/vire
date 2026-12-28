# Proposal

## Why

Vire's two test projects run sequential checks through custom console entry points. Moving to xUnit makes individual cases discoverable and filterable and lets the runner report failures across the suite.

## What Changes

- Migrate all existing deterministic core and Windows checks to named xUnit tests. Keep the core suite runnable across platforms and the Windows suite runnable without live battery telemetry or an interactive desktop.
- Preserve the tray message-loop smoke test as an explicit Windows desktop run and expose the existing live battery reading as a separate local diagnostic.
- Update the README with the new test and diagnostic commands. **BREAKING** for developer commands that currently invoke the test projects via `dotnet run` with the old arguments.

## Capabilities

### New Capabilities

### Modified Capabilities

## Impact

The change affects the two test projects, their shared helpers, the location of Windows diagnostic tooling, and the README. Both suites will acquire xUnit and test runner dependencies. Production testability refactors and additional coverage belong to later changes.
