# Contributing to Vire

## Development environment

- Install the **.NET 11 SDK**. Use `dotnet --list-sdks` to check that an 11.0 SDK is installed. The SDK restores the Windows API references and test packages through NuGet.
- Use **Windows 11** to build and run the full solution, the Windows tests, and the battery diagnostic. The core library and its tests also run on other platforms supported by .NET 11.
- Run the examples below from the repository root in PowerShell. Use an interactive Windows desktop for the opt-in tray tests.
- Install the **OpenSpec CLI** for spec work. To install the npm version used here, run `npm install -g @fission-ai/openspec@2.4.2` with Node.js 22.20.0 or later. Check it with `openspec --version`. If PowerShell blocks the npm script shim, use `openspec.cmd` for the commands below.

The Windows projects target `net11.0-windows` and Vire runs on Windows 11. The app builds its embedded C#/WinRT battery bindings from Windows SDK metadata restored by NuGet.

## OpenSpec workflow

OpenSpec records the behavior Vire promises and the work planned to change it. The current requirements and their scenarios live under [`openspec/specs/`](openspec/specs/). Each proposed change gets a directory under [`openspec/changes/`](openspec/changes/) with a proposal, spec deltas, a design when needed, and an implementation checklist.

1. Read the relevant current spec before changing behavior. Start with `openspec list --specs` and `openspec show <capability> --type spec`.
2. Plan behavior changes with the repository's [OpenSpec propose skill](.agents/skills/openspec-propose/SKILL.md) or scaffold one with `openspec new change <name>`. Describe the change in the proposal and capture expected behavior and scenarios in the spec deltas.
3. Implement and test against the tasks and scenarios. Use the [apply skill](.agents/skills/openspec-apply-change/SKILL.md) or inspect the checklist with `openspec instructions apply --change <name>`. Check off each task after implementing and verifying it.
4. Run `openspec validate <name> --strict`. Once the change is verified and approved for archiving, use the [archive skill](.agents/skills/openspec-archive-change/SKILL.md) or `openspec archive <name>` to apply the spec deltas and archive the change.

## Solution structure

[`Vire.slnx`](Vire.slnx) contains these projects.

| Project | Responsibility |
| --- | --- |
| [`src/Vire.Core`](src/Vire.Core/) | Platform-independent battery data and estimators for discharge runtime and time to full. |
| [`src/Vire`](src/Vire/) | Windows Forms tray app, Windows battery telemetry, monitoring, and tray presentation. |
| [`tests/Vire.Core.Tests`](tests/Vire.Core.Tests/) | Core tests for battery values and estimator behavior. |
| [`tests/Vire.Windows.Tests`](tests/Vire.Windows.Tests/) | Windows telemetry, monitor, tooltip, and taskbar tests, plus opt-in tray smoke tests. |
| [`tools/Vire.BatteryDiagnostic`](tools/Vire.BatteryDiagnostic/) | Console tool that prints the current normalized Windows battery reading. |

## Build and test

Run the core tests on any supported .NET 11 platform.

```powershell
dotnet test tests/Vire.Core.Tests -c Release
```

On Windows 11, build the solution and run both suites.

```powershell
dotnet build Vire.slnx -c Release
dotnet test Vire.slnx -c Release
```

The Windows suite includes a taskbar-mode test that creates and removes a temporary registry key under `HKEY_CURRENT_USER\Software`. The process needs write access there, which some sandboxes block.

### Tray smoke tests

The tray smoke tests are skipped unless `VIRE_RUN_TRAY_SMOKE` is set to `1`. Run them in an interactive Windows desktop session. They use simulated battery readings, so they can exercise charging and discharging without a battery or a physical charge cycle.

```powershell
$env:VIRE_RUN_TRAY_SMOKE = '1'
try {
    dotnet test tests/Vire.Windows.Tests -c Release --filter 'Category=TraySmoke'
} finally {
    Remove-Item Env:VIRE_RUN_TRAY_SMOKE
}
```

To run the entire solution suite with smoke tests enabled, use `dotnet test Vire.slnx -c Release` inside the same `try` block.

### Battery diagnostic

On Windows, run the diagnostic to print one live battery reading.

```powershell
dotnet run --project tools/Vire.BatteryDiagnostic -c Release
```

## Publish for Windows x64

Choose the framework-dependent build for machines with the **.NET 11 Desktop Runtime** installed. The self-contained build includes the runtime.

```powershell
dotnet publish src/Vire/Vire.csproj -c Release -r win-x64 --self-contained false -o artifacts/win-x64-framework
dotnet publish src/Vire/Vire.csproj -c Release -r win-x64 --self-contained true -o artifacts/win-x64-standalone
```

Keep all files in the chosen output directory together and run `Vire.exe` from that directory.

## GitHub CI and releases

CI builds and tests the solution on a GitHub-hosted Windows runner for pull requests and pushes to `main`. The tray smoke tests remain opt-in for interactive Windows sessions. To check a live battery reading, run the battery diagnostic on a Windows machine with a battery.

1. Update `<Version>` in [Vire.csproj](src/Vire/Vire.csproj) to the desired `MAJOR.MINOR.PATCH` and merge the change to `main`. Use a patch bump for fixes, a minor bump for compatible features, and a major bump for breaking changes after 1.0.
2. In GitHub, open **Actions → Release → Run workflow** and select the default branch. The workflow takes the version from that commit and reruns the Windows tests.
3. After the tests pass, the release run uploads the framework-dependent and self-contained Windows x64 ZIPs as workflow artifacts. It then creates the matching GitHub release and tag with generated notes and attaches both ZIPs to the release. Each tag can be released once.
