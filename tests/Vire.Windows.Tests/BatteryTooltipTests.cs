using Vire.Core;
using Xunit;
using PowerState = Vire.Core.PowerState;

namespace Vire.Windows.Tests;

public sealed class BatteryTooltipTests
{
    private static readonly BatteryTelemetry Display = new(new PowerState.Discharging(), new(89));

    [Fact]
    public void DischargeTooltipIncludesPercentageAndEstimatedDuration() =>
        Assert.Equal("Vire\n89%\nDischarging\nEstimated remaining: 5 h 24 min",
            BatteryTooltip.Format(Display, new AvailableEstimate(TimeSpan.FromMinutes(324), EstimateSource.Windows)));

    [Fact]
    public void UnknownPercentageOmitsItsLine() =>
        Assert.Equal("Vire\nDischarging\nEstimated remaining: 5 h 24 min",
            BatteryTooltip.Format(Display with { Percentage = null },
                new AvailableEstimate(TimeSpan.FromMinutes(324), EstimateSource.Windows)));

    [Fact]
    public void PositiveSubMinuteEstimateIsShownAsUnderOneMinute() =>
        Assert.EndsWith("under 1 min", BatteryTooltip.Format(Display,
            new AvailableEstimate(TimeSpan.FromSeconds(50), EstimateSource.Windows)));

    [Fact]
    public void PendingAndMissingEstimatesHaveDistinctText()
    {
        Assert.Equal("Vire\n89%\nDischarging\nEstimating…", BatteryTooltip.Format(Display, new PendingEstimate()));
        Assert.Equal("Vire\n89%\nDischarging\nEstimate unavailable", BatteryTooltip.Format(Display, default));
    }

    [Theory]
    [InlineData(typeof(PowerState.Charging), "Charging")]
    [InlineData(typeof(PowerState.Connected), "Connected to power")]
    [InlineData(typeof(PowerState.Unavailable), "Battery information unavailable")]
    public void OtherPowerStatesShowStatus(Type stateType, string expected)
    {
        var state = Assert.IsAssignableFrom<PowerState>(Activator.CreateInstance(stateType));
        var estimate = new AvailableEstimate(TimeSpan.FromHours(2), EstimateSource.Windows);
        Assert.Equal($"Vire\n89%\n{expected}", BatteryTooltip.Format(Display with { State = state }, estimate));
    }

    [Fact]
    public void NoBatteryOmitsPercentage() =>
        Assert.Equal("Vire\nNo battery detected",
            BatteryTooltip.Format(Display with { State = new PowerState.NoBattery() }, default));

    [Fact]
    public void LongestEstimateFitsTooltip() =>
        Assert.InRange(BatteryTooltip.Format(Display with { Percentage = new(100) },
            new AvailableEstimate(AvailableEstimate.MaximumDuration, EstimateSource.ObservedConsumption)).Length, 1, 127);
}
