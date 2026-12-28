# Vire

Vire shows estimated battery runtime in the Windows 11 notification area. Hover over the Vire icon to see battery status and, while discharging, the estimate when available. If Windows places Vire in the hidden icon menu, open that menu to find it. Right-click the icon and select **Exit** to stop monitoring.

Vire runs as a standard user and works offline. It keeps recent battery measurements in memory.

## Build and check

Use the .NET 11 SDK. Run the Windows checks on Windows 11. The core checks also run on other platforms with the SDK.

```powershell
dotnet build Vire.slnx -c Release
dotnet run --project tests/Vire.Core.Tests -c Release
dotnet run --project tests/Vire.Windows.Tests -c Release -- --tray-smoke
```

Add `--read-battery` after the `--` separator to display the current normalized Windows reading locally.

## Publish and run

For x64 Windows 11, choose the framework-dependent build when the .NET 11 Desktop Runtime is installed. The self-contained build includes its own runtime.

```powershell
dotnet publish src/Vire/Vire.csproj -c Release -r win-x64 --self-contained false -o artifacts/win-x64-framework
dotnet publish src/Vire/Vire.csproj -c Release -r win-x64 --self-contained true -o artifacts/win-x64-standalone
```

Keep the published files together and launch `Vire.exe` from the chosen output directory.
