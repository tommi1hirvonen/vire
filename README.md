# Vire

Vire shows battery status in the Windows 11 notification area. Hover over the Vire icon to see estimated battery runtime while discharging or a line such as `Estimated until full: 50 min` while actively charging, when enough battery data is available. The charging estimate accounts for slower charging near full. The time-to-full line disappears when charging pauses or the battery reaches 100%. If Windows places Vire in the hidden icon menu, open that menu to find it. Right-click the icon and select **Exit** to stop monitoring.

Vire runs as a standard user and works offline. It keeps recent battery measurements in memory and needs no charge history or calibration cycle.

## Run Vire

On Windows 11, keep the published files together and launch `Vire.exe`. The framework-dependent build requires the .NET 11 Desktop Runtime.

See [CONTRIBUTING.md](CONTRIBUTING.md) to set up a development environment, run tests, or publish a build.
