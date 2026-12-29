using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Vire.Core;
using Windows.Devices.Power;
using Windows.System.Power;

namespace Vire;

/// <summary>Combines Windows power status, battery state, and aggregate charging data into a snapshot.</summary>
internal static partial class WindowsBatteryTelemetry
{
    private const int SystemBatteryStateLevel = 5;

    /// <summary>Reads system-wide power status and queries supplemental sources when needed.</summary>
    internal static BatteryTelemetry Read()
    {
        SystemPowerStatus? basic = GetSystemPowerStatus(out var powerStatus) != 0 ? powerStatus : null;
        SystemBatteryState? detail = null;
        if (NeedsDetail(basic) &&
            CallNtPowerInformation(SystemBatteryStateLevel, 0, 0, out var batteryState,
                (uint)Marshal.SizeOf<SystemBatteryState>()) == 0)
        {
            detail = batteryState;
        }

        var telemetry = Decode(basic, detail);
        return OperatingSystem.IsWindowsVersionAtLeast(10, 0, 10240)
            ? ReadChargeReport(telemetry, ReadAggregateChargeReport)
            : telemetry;
    }

    [SupportedOSPlatform("windows10.0.10240")]
    private static AggregateChargeReport ReadAggregateChargeReport()
    {
        var report = Battery.AggregateBattery.GetReport();
        return new(report.Status == BatteryStatus.Charging, report.RemainingCapacityInMilliwattHours,
            report.FullChargeCapacityInMilliwattHours, report.ChargeRateInMilliwatts);
    }

    /// <summary>Enriches active charging telemetry with aggregate capacity and rate readings where available.</summary>
    internal static BatteryTelemetry ReadChargeReport(BatteryTelemetry telemetry, Func<AggregateChargeReport> read)
    {
        if (telemetry.State is not PowerState.Charging || telemetry.Percentage is { Value: 100 })
        {
            return telemetry;
        }

        AggregateChargeReport report;
        try
        {
            report = read();
        }
        catch (Exception exception) when (exception is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            Debug.WriteLine(exception);
            return telemetry;
        }

        // The source may have changed between the status read and the aggregate report.
        if (!report.IsCharging || report.Rate is < 0 and not int.MinValue)
        {
            return telemetry with { State = new PowerState.Unavailable(), NeedsRecheck = true };
        }

        // Keep usable fields when another field is unknown or the remaining capacity exceeds the target.
        var remaining = report.Remaining is >= 0 and < int.MaxValue ? report.Remaining : null;
        var full = report.Full is > 0 and < int.MaxValue ? report.Full : null;
        return telemetry with
        {
            RemainingEnergy = remaining is { } energy && !(remaining > full) ? new BatteryEnergy(energy) : null,
            FullChargeEnergy = full is { } capacity ? new BatteryEnergy(capacity) : null,
            ReportedCharge = report.Rate is > 0 and < int.MaxValue ? new ChargeRate(report.Rate.Value) : null
        };
    }

    /// <summary>Raw aggregate battery values before validation, with capacity in mWh and rate in mW.</summary>
    internal readonly record struct AggregateChargeReport(bool IsCharging, int? Remaining, int? Full, int? Rate);

    /// <summary>Determines whether basic status leaves the power state or discharge runtime unresolved.</summary>
    internal static bool NeedsDetail(SystemPowerStatus? status)
    {
        if (status is not { } basic)
        {
            return true;
        }

        var (present, online, charging) = DecodeStatus(basic);
        return present != false && (present is null || online is null || charging is null ||
            (online == false && (charging == true || Runtime(basic.BatteryLifeTime) is null)));
    }

    /// <summary>Normalizes optional native readings and flags contradictions for a prompt reread.</summary>
    internal static BatteryTelemetry Decode(SystemPowerStatus? basic, SystemBatteryState? detail)
    {
        var (present, online, charging) = basic is { } status ? DecodeStatus(status) : default;
        BatteryPercentage? percentage = basic is { BatteryLifePercent: <= 100 } valid
            ? new BatteryPercentage(valid.BatteryLifePercent)
            : null;

        var discharging = present == true && online == false && charging == false;
        if (detail is { } battery)
        {
            var detailPresent = battery.BatteryPresent != 0;
            var detailOnline = battery.AcOnLine != 0;
            var detailCharging = battery.Charging != 0;
            var detailDischarging = battery.Discharging != 0;
            // The calls are separate snapshots. Merge only when their known power flags agree.
            var powerConflict = Disagrees(online, detailOnline);
            var conflict = Disagrees(present, detailPresent) || powerConflict ||
                (detailPresent && (Disagrees(charging, detailCharging) || (discharging && !detailDischarging)));

            if (conflict || (detailCharging && detailDischarging))
            {
                return new(new PowerState.Unavailable(), percentage, NeedsRecheck: true)
                {
                    ExternalPower = powerConflict ? null : detailOnline
                };
            }

            present = detailPresent;
            online = detailOnline;
            charging = detailCharging;
            discharging = detailDischarging;
        }

        if (present == false)
        {
            return new(new PowerState.NoBattery()) { ExternalPower = online };
        }

        if (present == true && online == true && charging is { } isCharging)
        {
            PowerState state = isCharging ? new PowerState.Charging() : new PowerState.Connected();
            return new(state, percentage) { ExternalPower = true };
        }

        if (present != true || online != false || charging != false || !discharging)
        {
            return new(new PowerState.Unavailable(), percentage, NeedsRecheck: online == false && charging == true)
            {
                ExternalPower = online
            };
        }

        var windowsRuntime = (basic is { } primary ? Runtime(primary.BatteryLifeTime) : null)
            ?? (detail is { } secondary ? Runtime(secondary.EstimatedTime) : null);
        // The native rate is signed. Convert a known discharge rate to a positive magnitude.
        DischargeRate? rate = detail is { Rate: < 0 and not int.MinValue } validRate
            ? new DischargeRate(-(double)validRate.Rate)
            : null;

        return new(new PowerState.Discharging(), percentage, windowsRuntime,
            Energy(detail?.RemainingCapacity), rate, Energy(detail?.MaxCapacity)) { ExternalPower = false };
    }

    private static (bool? Present, bool? Online, bool? Charging) DecodeStatus(SystemPowerStatus status)
    {
        const byte unknownFlag = 255;
        const byte noSystemBatteryFlag = 128;
        const byte chargingFlag = 8;

        bool? present = status.BatteryFlag == unknownFlag ? null : (status.BatteryFlag & noSystemBatteryFlag) == 0;
        bool? charging = present == true ? (status.BatteryFlag & chargingFlag) != 0 : null;
        bool? online = status.ACLineStatus switch { 0 => false, 1 => true, _ => null };
        return (present, online, charging);
    }

    private static bool Disagrees(bool? value, bool other) => value.HasValue && value.Value != other;

    private static TimeSpan? Runtime(uint seconds) =>
        seconds > 0 && seconds <= AvailableEstimate.MaximumDuration.TotalSeconds
            ? TimeSpan.FromSeconds(seconds)
            : null;

    private static BatteryEnergy? Energy(uint? milliwattHours) =>
        milliwattHours is <= int.MaxValue ? new BatteryEnergy((int)milliwattHours.Value) : null;

    /// <summary>Native SYSTEM_POWER_STATUS layout returned by GetSystemPowerStatus.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SystemPowerStatus
    {
        internal byte ACLineStatus;
        internal byte BatteryFlag;
        internal byte BatteryLifePercent;
        internal byte SystemStatusFlag;
        internal uint BatteryLifeTime;
        internal uint BatteryFullLifeTime;
    }

    /// <summary>Native SYSTEM_BATTERY_STATE layout returned by CallNtPowerInformation.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SystemBatteryState
    {
        internal byte AcOnLine;
        internal byte BatteryPresent;
        internal byte Charging;
        internal byte Discharging;
        // Preserve the native bytes between the status flags and the first capacity field.
        private uint _reservedAndTag;
        internal uint MaxCapacity;
        internal uint RemainingCapacity;
        internal int Rate;
        internal uint EstimatedTime;
        internal uint DefaultAlert1;
        internal uint DefaultAlert2;
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetSystemPowerStatus(out SystemPowerStatus status);

    [LibraryImport("powrprof.dll")]
    private static partial int CallNtPowerInformation(
        int informationLevel, nint input, uint inputSize, out SystemBatteryState output, uint outputSize);
}
