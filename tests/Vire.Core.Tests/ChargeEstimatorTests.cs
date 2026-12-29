using Xunit;

namespace Vire.Core.Tests;

public sealed class ChargeEstimatorTests
{
    private readonly ManualTimeProvider _clock = new();
    private readonly ChargeEstimator _estimator;

    public ChargeEstimatorTests() => _estimator = new(_clock);

    [Theory]
    [InlineData(30_000, 50, 210.707843)]
    [InlineData(54_000, 90, 49.437553)]
    [InlineData(54_000, null, 49.437553)]
    public void FirstReadingUsesLiveRateAndTaper(int remaining, int? percent, double expectedMinutes)
    {
        var estimate = Assert.IsType<AvailableEstimate>(_estimator.Update(Charging(remaining, percent, 12_000)).Value);

        Assert.Equal(expectedMinutes, estimate.Duration.TotalMinutes, precision: 4);
        Assert.Equal(EstimateSource.ReportedChargeRate, estimate.Source);
    }

    [Fact]
    public void ReportedRateChangesAreSmoothed()
    {
        _estimator.Update(Charging(30_000, 50, 12_000));
        _clock.Advance(TimeSpan.FromMinutes(2));
        var current = Charging(30_600, 51, 24_000);
        var smoothed = Assert.IsType<AvailableEstimate>(_estimator.Update(current).Value);
        var immediate = Assert.IsType<AvailableEstimate>(new ChargeEstimator(_clock).Update(current).Value);

        Assert.True(smoothed.Duration > immediate.Duration);
        Assert.True(smoothed.Duration < TimeSpan.FromMinutes(200));
    }

    [Fact]
    public void MissingReportedRateUsesObservedGainAfterEnoughTime()
    {
        Assert.IsType<PendingEstimate>(_estimator.Update(Charging(54_000, 90, null)).Value);
        _clock.Advance(TimeSpan.FromMinutes(2));
        var estimate = Assert.IsType<AvailableEstimate>(_estimator.Update(Charging(54_400, 91, null)).Value);

        Assert.Equal(EstimateSource.ObservedCharging, estimate.Source);
        Assert.InRange(estimate.Duration.TotalMinutes, 44, 49);
    }

    [Fact]
    public void PendingExpiresWhenChargeDoesNotIncreaseAndRecoversWithFreshGain()
    {
        var stalled = Charging(54_000, 90, null);
        Assert.IsType<PendingEstimate>(_estimator.Update(stalled).Value);
        for (var i = 0; i < 3; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(2));
            _estimator.Update(stalled);
        }

        Assert.IsType<UnavailableEstimate>(_estimator.Update(stalled).Value);
        _clock.Advance(TimeSpan.FromMinutes(2));
        Assert.IsType<AvailableEstimate>(_estimator.Update(Charging(54_400, 91, null)).Value);
    }

    [Fact]
    public void AnUnchangedGaugeInvalidatesAnImplausiblyHighReportedRate()
    {
        var stalled = Charging(30_000, 50, 24_000);
        Assert.IsType<AvailableEstimate>(_estimator.Update(stalled).Value);
        _clock.Advance(TimeSpan.FromMinutes(2));
        Assert.IsType<UnavailableEstimate>(_estimator.Update(stalled).Value);
    }

    [Fact]
    public void ImplausibleDurationIsNeverPublished()
    {
        var slow = Charging(30_000, 50, 0.1);
        Assert.IsNotType<AvailableEstimate>(_estimator.Update(slow).Value);
        for (var i = 0; i < 2; i++)
        {
            _clock.Advance(TimeSpan.FromMinutes(2));
            Assert.IsNotType<AvailableEstimate>(_estimator.Update(slow).Value);
        }

        _clock.Advance(TimeSpan.FromMinutes(2));
        Assert.IsType<UnavailableEstimate>(_estimator.Update(slow).Value);
    }

    [Theory]
    [InlineData(7, 54_400, 60_000)]
    [InlineData(2, 54_400, 58_000)]
    [InlineData(2, 51_000, 60_000)]
    [InlineData(0, 59_000, 60_000)]
    public void DiscontinuitiesStartANewObservationWindow(int minutes, int remaining, int full)
    {
        _estimator.Update(Charging(54_000, 90, null));
        _clock.Advance(TimeSpan.FromMinutes(2));
        Assert.IsType<AvailableEstimate>(_estimator.Update(Charging(54_200, 90, null)).Value);
        _clock.Advance(TimeSpan.FromMinutes(minutes));

        var reading = Charging(remaining, 91, null) with { FullChargeEnergy = new(full) };
        Assert.IsType<PendingEstimate>(_estimator.Update(reading).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChargingPauseOrMissingCapacityClearsPreviousObservations(bool missingCapacity)
    {
        var first = Charging(54_000, 90, null);
        _estimator.Update(first);
        _clock.Advance(TimeSpan.FromMinutes(2));
        var interrupted = missingCapacity ? first with { FullChargeEnergy = null } :
            new BatteryTelemetry(new PowerState.Connected(), new(90));
        Assert.IsType<UnavailableEstimate>(_estimator.Update(interrupted).Value);
        Assert.IsType<PendingEstimate>(_estimator.Update(Charging(54_400, 91, null)).Value);
    }

    [Fact]
    public void ReportedFullSuppressesAnEstimateEvenWhenCapacityIsLower()
    {
        Assert.IsType<UnavailableEstimate>(_estimator.Update(Charging(59_000, 100, 4_000)).Value);
    }

    private static BatteryTelemetry Charging(int remaining, int? percent, double? rate) =>
        new(new PowerState.Charging(), percent is { } value ? new BatteryPercentage(value) : null,
            RemainingEnergy: new(remaining))
        {
            ExternalPower = true,
            FullChargeEnergy = new(60_000),
            ReportedCharge = rate is { } milliwatts ? new ChargeRate(milliwatts) : null
        };
}
