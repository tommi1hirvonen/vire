using System.Runtime.InteropServices;
using Vire.Core;
using Windows.System.Power;
using Xunit;
using static Vire.WindowsBatteryTelemetry;
using PowerState = Vire.Core.PowerState;

namespace Vire.Windows.Tests;

public sealed class WindowsBatteryTelemetryTests
{
    private static readonly SystemPowerStatus Basic = new()
    {
        BatteryLifePercent = 89,
        BatteryLifeTime = 3600
    };

    private static readonly SystemBatteryState Detail = new()
    {
        BatteryPresent = 1,
        Discharging = 1,
        MaxCapacity = 50_000,
        RemainingCapacity = 36_000,
        Rate = -8_000,
        EstimatedTime = 7200
    };

    private static readonly SystemPowerStatus Fallback = Basic with
    {
        BatteryLifeTime = uint.MaxValue,
        BatteryLifePercent = 255
    };

    private static readonly BatteryTelemetry Charging = Decode(Basic with { ACLineStatus = 1, BatteryFlag = 8 }, null);

    [Fact]
    public void NativeStructuresMatchWindowsLayout()
    {
        Assert.Equal(12, Marshal.SizeOf<SystemPowerStatus>());
        Assert.Equal(4, Marshal.OffsetOf<SystemPowerStatus>(nameof(SystemPowerStatus.BatteryLifeTime)).ToInt32());
        Assert.Equal(32, Marshal.SizeOf<SystemBatteryState>());
        Assert.Equal(8, Marshal.OffsetOf<SystemBatteryState>(nameof(SystemBatteryState.MaxCapacity)).ToInt32());
        Assert.Equal(16, Marshal.OffsetOf<SystemBatteryState>(nameof(SystemBatteryState.Rate)).ToInt32());
        Assert.Equal(20, Marshal.OffsetOf<SystemBatteryState>(nameof(SystemBatteryState.EstimatedTime)).ToInt32());
    }

    [Fact]
    public void BasicRuntimeCanBeUsedWithoutDetail()
    {
        Assert.False(NeedsDetail(Basic));
        Assert.Equal(TimeSpan.FromHours(1), Decode(Basic, null).WindowsRuntime);
    }

    [Fact]
    public void MissingReadingsProduceUnavailableState()
    {
        var telemetry = Decode(null, null);
        Assert.IsType<PowerState.Unavailable>(telemetry.State);
        Assert.Null(telemetry.ExternalPower);
    }

    [Theory]
    [InlineData(0, 128, false)]
    [InlineData(1, 128, true)]
    [InlineData(1, 255, true)]
    [InlineData(255, 255, null)]
    public void PowerSourceIsRetainedWithoutBatteryStatus(byte online, byte flags, bool? expectedPower) =>
        Assert.Equal(expectedPower, Decode(Basic with { ACLineStatus = online, BatteryFlag = flags }, null).ExternalPower);

    [Fact]
    public void BatteryConflictRetainsAgreedExternalPower()
    {
        var telemetry = Decode(Basic with { ACLineStatus = 1 }, Detail with { AcOnLine = 1, Charging = 1, Discharging = 0 });
        Assert.IsType<PowerState.Unavailable>(telemetry.State);
        Assert.True(telemetry.NeedsRecheck);
        Assert.True(telemetry.ExternalPower);
    }

    [Theory]
    [InlineData(0, 128, typeof(PowerState.NoBattery))]
    [InlineData(1, 8, typeof(PowerState.Charging))]
    [InlineData(1, 0, typeof(PowerState.Connected))]
    [InlineData(0, 255, typeof(PowerState.Unavailable))]
    public void BasicFlagsDeterminePowerState(byte online, byte flags, Type expectedState) =>
        Assert.IsType(expectedState, Decode(Basic with { ACLineStatus = online, BatteryFlag = flags }, null).State);

    [Fact]
    public void DetailSuppliesRuntimeCapacityAndRateWithoutPercentage()
    {
        Assert.True(NeedsDetail(Fallback));
        var telemetry = Decode(Fallback, Detail);
        Assert.Equal(TimeSpan.FromHours(2), telemetry.WindowsRuntime);
        Assert.Null(telemetry.Percentage);
        Assert.Equal(new BatteryEnergy(36_000), telemetry.RemainingEnergy);
        Assert.Equal(new DischargeRate(8_000), telemetry.ReportedDischarge);
    }

    [Fact]
    public void UnknownDetailValuesAreOmitted()
    {
        var telemetry = Decode(Fallback, Detail with
        {
            RemainingCapacity = uint.MaxValue,
            EstimatedTime = uint.MaxValue,
            Rate = int.MinValue
        });
        Assert.Null(telemetry.RemainingEnergy);
        Assert.Null(telemetry.ReportedDischarge);
        Assert.Null(telemetry.WindowsRuntime);
    }

    [Fact]
    public void ConflictingReadingsRetainPercentageAndRequestRecheck()
    {
        var telemetry = Decode(Basic, Detail with { AcOnLine = 1, Discharging = 0 });
        Assert.IsType<PowerState.Unavailable>(telemetry.State);
        Assert.True(telemetry.NeedsRecheck);
        Assert.Equal(new BatteryPercentage(89), telemetry.Percentage);
        Assert.Null(telemetry.WindowsRuntime);
        Assert.Null(telemetry.ExternalPower);
    }

    [Theory]
    [InlineData(12_000)]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(int.MinValue)]
    [InlineData(int.MaxValue)]
    public void ChargingReportRetainsCapacityIndependentlyOfRate(int? rate)
    {
        var telemetry = ReadChargeReport(Charging, () => new(BatteryStatus.Charging, 48_000, 54_000, rate));

        Assert.Equal(new BatteryEnergy(48_000), telemetry.RemainingEnergy);
        Assert.Equal(new BatteryEnergy(54_000), telemetry.FullChargeEnergy);
        Assert.Equal(rate == 12_000 ? new ChargeRate(12_000) : (ChargeRate?)null, telemetry.ReportedCharge);
        Assert.Null(telemetry.DesignEnergy);
        Assert.Null(telemetry.ReportedDischarge);
    }

    [Fact]
    public void IncompatibleCapacityDoesNotInvalidateStatus()
    {
        var telemetry = ReadChargeReport(Charging, () => new(BatteryStatus.Charging, 55_000, 54_000, 12_000));

        Assert.IsType<PowerState.Charging>(telemetry.State);
        Assert.Null(telemetry.RemainingEnergy);
        Assert.Equal(new BatteryPercentage(89), telemetry.Percentage);
    }

    [Fact]
    public void OptionalChargeReportFailureRetainsPrimaryReading() =>
        Assert.Equal(Charging, ReadChargeReport(Charging, () => throw new COMException()));

    [Theory]
    [InlineData(BatteryStatus.NotPresent, null)]
    [InlineData(BatteryStatus.Discharging, -8_000)]
    [InlineData(BatteryStatus.Idle, 0)]
    [InlineData(BatteryStatus.Charging, -8_000)]
    public void ConflictingChargeReportRequestsRefresh(BatteryStatus status, int? rate)
    {
        var telemetry = ReadChargeReport(Charging, () => new(status, 48_000, 54_000, rate));

        Assert.IsType<PowerState.Unavailable>(telemetry.State);
        Assert.True(telemetry.NeedsRecheck);
        Assert.True(telemetry.ExternalPower);
        Assert.Equal(new BatteryPercentage(89), telemetry.Percentage);
        Assert.Null(telemetry.ReportedCharge);
    }

    [Fact]
    public void ReadsAggregateReportOnlyWhileChargingBelowFull()
    {
        var full = Charging with { Percentage = new(100) };
        var connected = Charging with { State = new PowerState.Connected() };
        Assert.Equal(full, ReadChargeReport(full, () => throw new NotSupportedException()));
        Assert.Equal(connected, ReadChargeReport(connected, () => throw new NotSupportedException()));
    }
}
