# Design

## Context

Both projects are already in `Vire.slnx`. Core tests target `net11.0`. Windows tests target `net11.0-windows` and use the app's existing friend assembly access. The Windows runner currently mixes deterministic checks with two optional commands. See [proposal.md](proposal.md) for the scope of the migration.

## Goals / Non-Goals

- Give tests independent names, setup, and failure reporting while preserving the original inputs and assertions.
- Keep timing under test control and let a default Windows test run complete without a tray or actual battery.
- Limit production project changes to internal access metadata if needed for the diagnostic. Estimation, native telemetry, and tray behavior follow the existing application specs.

## Decisions

1. **Use xUnit v3 with VSTest.** Keep both projects and their target frameworks. Use compatible, pinned xUnit, Visual Studio adapter, and test SDK package versions. The xUnit v3 entry point can retain executable output. The VSTest path supports `dotnet test` with the solution's current SDK configuration, so a Microsoft.Testing.Platform migration has no dependency role here.
2. **Organize around behaviors.** Use facts for stateful sequences and theories for independent data variations. Keep the shared manual clock and remove the shared assertion helper once its timer guard and every check have been ported. Each monitor case owns a clock, monitor, read queue, and dispatcher. Make dispatcher posting thread-safe and await expected callbacks with a bounded wait before draining on the test side. Run timer and monitor actions serially and use a controlled completion path for disposal scenarios, where a new callback may legitimately never be posted.
3. **Run tray smoke as opt-in xUnit integration coverage.** Keep it in the Windows test project with a `Category=TraySmoke` trait and a skip condition unless `VIRE_RUN_TRAY_SMOKE=1`. A trait alone would require every caller to remember a filter. Preserve the dedicated STA thread, message pump, failure propagation, deadlines, and both exit paths.
4. **Give the live reading its own console command.** Use a small Windows console project under `tools/Vire.BatteryDiagnostic` that prints the result of the existing `WindowsBatteryTelemetry.Read()` once. The existing assertion-free diagnostic is useful on batteryless systems too. A dedicated friend assembly entry keeps this API internal and lets the diagnostic be launched directly without a test adapter, test output capture, or a switch on the tray app.

## Risks / Trade-offs

- Losing assertions when splitting the sequential runs → compare each original scenario and assertion with the resulting test cases before removing the runners.
- Timing assumptions based on inline task continuations → coordinate posted work explicitly and keep elapsed monitor time on the manual clock.
- Tray smoke requires an interactive desktop → verify the default skip during the solution run. Confirm actual execution with the environment flag and trait filter if an interactive Windows desktop is available.

## Migration Plan

Convert the runners and preserve both optional workflows before replacing the README commands. Verify the Release build, named discovery, the standalone core test run and its dependencies, and a live diagnostic reading from the Windows host. Run the core tests on a non-Windows host and the opt-in tray smoke on an interactive Windows desktop if those environments are available. This change has no persisted state migration.
