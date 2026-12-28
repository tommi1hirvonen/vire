using System.Runtime.InteropServices;
using Vire;
using Vire.Core;
using static Vire.WindowsBatteryTelemetry;
using PowerState = Vire.Core.PowerState;

Check.Equal(12, Marshal.SizeOf<SystemPowerStatus>());
Check.Equal(4, Marshal.OffsetOf<SystemPowerStatus>(nameof(SystemPowerStatus.BatteryLifeTime)).ToInt32());
Check.Equal(32, Marshal.SizeOf<SystemBatteryState>());
Check.Equal(8, Marshal.OffsetOf<SystemBatteryState>(nameof(SystemBatteryState.MaxCapacity)).ToInt32());
Check.Equal(16, Marshal.OffsetOf<SystemBatteryState>(nameof(SystemBatteryState.Rate)).ToInt32());
Check.Equal(20, Marshal.OffsetOf<SystemBatteryState>(nameof(SystemBatteryState.EstimatedTime)).ToInt32());

var basic = new SystemPowerStatus
{
    BatteryLifePercent = 89,
    BatteryLifeTime = 3600
};
Check.Equal(false, NeedsDetail(basic));
Check.Equal<TimeSpan?>(TimeSpan.FromHours(1), Decode(basic, null).WindowsRuntime);
Check.True(Decode(null, null).State is PowerState.Unavailable);
Check.True(Decode(basic with { BatteryFlag = 128 }, null).State is PowerState.NoBattery);
Check.True(Decode(basic with { ACLineStatus = 1, BatteryFlag = 8 }, null).State is PowerState.Charging);
Check.True(Decode(basic with { ACLineStatus = 1 }, null).State is PowerState.Connected);
Check.True(Decode(basic with { BatteryFlag = 255 }, null).State is PowerState.Unavailable);

var detail = new SystemBatteryState
{
    BatteryPresent = 1,
    Discharging = 1,
    MaxCapacity = 50_000,
    RemainingCapacity = 36_000,
    Rate = -8_000,
    EstimatedTime = 7200
};
var fallback = basic with { BatteryLifeTime = uint.MaxValue, BatteryLifePercent = 255 };
Check.True(NeedsDetail(fallback));
var decoded = Decode(fallback, detail);
Check.Equal<TimeSpan?>(TimeSpan.FromHours(2), decoded.WindowsRuntime);
Check.Equal<BatteryPercentage?>(null, decoded.Percentage);
Check.Equal<BatteryEnergy?>(new BatteryEnergy(36_000), decoded.RemainingEnergy);
Check.Equal<DischargeRate?>(new DischargeRate(8_000), decoded.ReportedDischarge);
var unknown = Decode(fallback, detail with
{
    RemainingCapacity = uint.MaxValue,
    EstimatedTime = uint.MaxValue,
    Rate = int.MinValue
});
Check.Equal<BatteryEnergy?>(null, unknown.RemainingEnergy);
Check.Equal<DischargeRate?>(null, unknown.ReportedDischarge);
Check.Equal<TimeSpan?>(null, unknown.WindowsRuntime);
var conflict = Decode(basic, detail with { AcOnLine = 1, Discharging = 0 });
Check.True(conflict is { State: PowerState.Unavailable, NeedsRecheck: true });
Check.Equal<BatteryPercentage?>(new BatteryPercentage(89), conflict.Percentage);
Check.Equal<TimeSpan?>(null, conflict.WindowsRuntime);

var display = decoded with { Percentage = new(89) };
Check.Equal("Vire • 89% • Discharging • Estimated remaining: 5 h 24 min",
    BatteryTooltip.Format(display, new AvailableEstimate(TimeSpan.FromMinutes(324), EstimateSource.Windows)));
Check.True(BatteryTooltip.Format(display, new AvailableEstimate(TimeSpan.FromSeconds(50), EstimateSource.Windows))
    .EndsWith("under 1 min"));
Check.True(BatteryTooltip.Format(display, new PendingEstimate()).EndsWith("Estimating…"));
Check.True(BatteryTooltip.Format(display, default).EndsWith("Estimate unavailable"));
Check.True(BatteryTooltip.Format(display with { State = new PowerState.Charging() }, default).EndsWith("Charging"));
Check.True(BatteryTooltip.Format(display with { State = new PowerState.Connected() }, default).EndsWith("Connected to power"));
Check.True(BatteryTooltip.Format(conflict, default).EndsWith("Battery information unavailable"));
Check.Equal("Vire • No battery detected",
    BatteryTooltip.Format(display with { State = new PowerState.NoBattery() }, default));
Check.True(BatteryTooltip.Format(display with { Percentage = new(100) },
    new AvailableEstimate(AvailableEstimate.MaximumDuration, EstimateSource.ObservedConsumption)).Length <= 127);

if (args.Contains("--read-battery"))
{
    Console.WriteLine(Read());
}

MonitorChecks.Run();
if (args.Contains("--tray-smoke"))
{
    TraySmoke.Run();
}

Console.WriteLine("Windows checks passed.");
