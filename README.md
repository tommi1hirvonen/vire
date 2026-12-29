# Vire

Vire shows battery status in the Windows 11 notification area. Hover over the Vire icon to see estimated battery runtime while discharging or a line such as `Estimated until full: 50 min` while actively charging, when enough battery data is available. The charging estimate accounts for slower charging near full. The time-to-full line disappears when charging pauses or the battery reaches 100%. If Windows places Vire in the hidden icon menu, open that menu to find it. Right-click the icon and select **Exit** to stop monitoring.

Vire runs as a standard user and works offline. It keeps recent battery measurements in memory and needs no charge history or calibration cycle.

## Build and check

Use the .NET 11 SDK. The core tests run on any supported platform.

```powershell
dotnet test tests/Vire.Core.Tests -c Release
```

On Windows 11, build the solution and run both suites.

```powershell
dotnet build Vire.slnx -c Release
dotnet test Vire.slnx -c Release
```

To run the tray smoke tests, use an interactive Windows desktop session.

```powershell
$env:VIRE_RUN_TRAY_SMOKE = '1'
try {
    dotnet test tests/Vire.Windows.Tests -c Release --filter 'Category=TraySmoke'
} finally {
    Remove-Item Env:VIRE_RUN_TRAY_SMOKE
}
```

To print the current normalized battery reading on Windows, run the diagnostic.

```powershell
dotnet run --project tools/Vire.BatteryDiagnostic -c Release
```

## Publish and run

For x64 Windows 11, choose the framework-dependent build when the .NET 11 Desktop Runtime is installed. The self-contained build includes its own runtime.

```powershell
dotnet publish src/Vire/Vire.csproj -c Release -r win-x64 --self-contained false -o artifacts/win-x64-framework
dotnet publish src/Vire/Vire.csproj -c Release -r win-x64 --self-contained true -o artifacts/win-x64-standalone
```

Keep the published files together and launch `Vire.exe` from the chosen output directory.
