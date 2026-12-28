using System.Runtime.InteropServices;
using Vire.Core;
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
}
