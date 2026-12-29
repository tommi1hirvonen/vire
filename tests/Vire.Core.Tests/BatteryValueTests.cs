using Xunit;

namespace Vire.Core.Tests;

public sealed class BatteryValueTests
{
    [Fact]
    public void PartialTelemetryPreservesPowerState()
    {
        var telemetry = new BatteryTelemetry(new PowerState.Discharging());
        Assert.Null(telemetry.Percentage);
        Assert.IsType<PowerState.Discharging>(telemetry.State);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void PercentageAcceptsBounds(int value) =>
        Assert.Equal(value, new BatteryPercentage(value).Value);

    [Fact]
    public void InvalidBatteryValuesAreRejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new BatteryPercentage(101));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new BatteryEnergy(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DischargeRate(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new DischargeRate(double.NaN));
        Assert.False(default(DischargeRate).IsValid);
        Assert.Throws<ArgumentOutOfRangeException>(() => new AvailableEstimate(TimeSpan.Zero, EstimateSource.Windows));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void InvalidChargeRatesAreRejected(double rate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = new ChargeRate(rate));
        Assert.False(default(ChargeRate).IsValid);
    }

    [Fact]
    public void RuntimeEstimateSupportsDefaultAndAvailableValues()
    {
        Assert.Null(default(RuntimeEstimate).Value);
        RuntimeEstimate estimate = new AvailableEstimate(TimeSpan.FromMinutes(40), EstimateSource.Windows);
        Assert.Equal(EstimateSource.Windows, Assert.IsType<AvailableEstimate>(estimate.Value).Source);
    }
}
