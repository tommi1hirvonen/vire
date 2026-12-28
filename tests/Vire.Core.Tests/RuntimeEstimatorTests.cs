using Vire.Core;
using Xunit;

namespace Vire.Core.Tests;

public sealed class RuntimeEstimatorTests
{
    private static readonly BatteryTelemetry Discharge = new(new PowerState.Discharging(),
        RemainingEnergy: new(36_000), ReportedDischarge: new(8_000));
    private static readonly BatteryTelemetry Observed = Discharge with { ReportedDischarge = null };

    private readonly ManualTimeProvider _clock = new();
    private readonly RuntimeEstimator _estimator;

    public RuntimeEstimatorTests() => _estimator = new(_clock);

    [Theory]
    [InlineData(5940)]
    [InlineData(10)]
    public void PrefersValidWindowsRuntime(int seconds)
    {
        var runtime = TimeSpan.FromSeconds(seconds);
        Assert.Equal(runtime, Duration(_estimator.Update(Discharge with { WindowsRuntime = runtime }), EstimateSource.Windows));
        Assert.Equal(TimeSpan.FromHours(4.5), Duration(_estimator.Update(Discharge), EstimateSource.ReportedDischargeRate));
    }

    [Fact]
    public void InvalidWindowsRuntimeFallsBackToReportedRate() =>
        Assert.Equal(TimeSpan.FromHours(4.5), Duration(
            _estimator.Update(Discharge with { WindowsRuntime = TimeSpan.FromDays(100) }), EstimateSource.ReportedDischargeRate));

    [Fact]
    public void ReportedRateSmoothsAcrossIrregularIntervals()
    {
        Assert.Equal(TimeSpan.FromHours(4.5), Duration(_estimator.Update(Discharge), EstimateSource.ReportedDischargeRate));
        var changed = Discharge with { ReportedDischarge = new(16_000) };
        _clock.Advance(TimeSpan.FromSeconds(20));
        AssertSmoothed(20);
        _clock.Advance(TimeSpan.FromSeconds(70));
        AssertSmoothed(90);

        void AssertSmoothed(double seconds)
        {
            double rate = 16_000 - 8_000 * Math.Exp(-seconds / 120);
            double actualHours = Duration(_estimator.Update(changed), EstimateSource.ReportedDischargeRate).TotalHours;
            Assert.InRange(Math.Abs(actualHours - 36_000 / rate), 0, 0.00001);
        }
    }

    [Fact]
    public void CapacityDiscontinuitiesPreserveReportedRateSmoothing()
    {
        var initial = Discharge with { DesignEnergy = new(50_000) };
        _estimator.Update(initial);

        var recalibrated = initial with { RemainingEnergy = new(37_000), ReportedDischarge = new(16_000) };
        var designChanged = recalibrated with { DesignEnergy = new(51_000) };

        _clock.Advance(TimeSpan.FromMinutes(1));
        AssertSmoothed(recalibrated, 60);
        _clock.Advance(TimeSpan.FromMinutes(1));
        AssertSmoothed(designChanged, 120);

        void AssertSmoothed(BatteryTelemetry reading, double seconds)
        {
            double rate = 16_000 - 8_000 * Math.Exp(-seconds / 120);
            double actualHours = Duration(_estimator.Update(reading), EstimateSource.ReportedDischargeRate).TotalHours;
            Assert.Equal(37_000 / rate, actualHours, precision: 6);
        }
    }

    [Fact]
    public void InvalidReportedRateClearsSmoothing()
    {
        _estimator.Update(Discharge);
        Assert.IsNotType<AvailableEstimate>(_estimator.Update(Discharge with { ReportedDischarge = default(DischargeRate) }).Value);
        Assert.Equal(TimeSpan.FromHours(2.25), Duration(
            _estimator.Update(Discharge with { ReportedDischarge = new(16_000) }), EstimateSource.ReportedDischargeRate));
    }

    [Fact]
    public void ImplausiblyLongRateEstimateIsExcluded() =>
        Assert.IsNotType<AvailableEstimate>(_estimator.Update(Discharge with { ReportedDischarge = new(1) }).Value);

    [Fact]
    public void ObservedEstimateTracksCapacityLossAndResetsAfterAnIncrease()
    {
        AssertPending(_estimator.Update(Observed));
        AssertPending(SampleAfter(1, 35_850));
        Assert.Equal(TimeSpan.FromMinutes(238), Duration(SampleAfter(1, 35_700), EstimateSource.ObservedConsumption));
        Assert.True(Duration(SampleAfter(2, 35_100), EstimateSource.ObservedConsumption) < TimeSpan.FromHours(3));
        AssertPending(SampleAfter(1, 36_000));
    }

    [Fact]
    public void FlatCapacityBecomesUnavailableAndRecoversAfterLoss()
    {
        AssertPending(_estimator.Update(Observed));
        for (int minute = 1; minute < 5; minute++)
        {
            AssertPending(SampleAfter(1, 36_000));
        }

        Assert.IsType<UnavailableEstimate>(SampleAfter(1, 36_000).Value);
        Assert.Equal(EstimateSource.ObservedConsumption,
            Assert.IsType<AvailableEstimate>(SampleAfter(1, 35_850).Value).Source);
    }

    [Theory]
    [InlineData("stale gap")]
    [InlineData("telemetry loss")]
    [InlineData("external power")]
    [InlineData("explicit reset")]
    public void DiscontinuityClearsObservationHistory(string discontinuity)
    {
        AssertPending(_estimator.Update(Observed));
        AssertPending(SampleAfter(1, 35_850));
        Assert.IsType<AvailableEstimate>(SampleAfter(1, 35_700).Value);

        switch (discontinuity)
        {
            case "stale gap":
                _clock.Advance(TimeSpan.FromMinutes(3));
                break;
            case "telemetry loss":
                Assert.IsType<UnavailableEstimate>(_estimator.Update(Observed with { RemainingEnergy = null }).Value);
                break;
            case "external power":
                Assert.IsType<UnavailableEstimate>(_estimator.Update(Observed with { State = new PowerState.Connected() }).Value);
                break;
            case "explicit reset":
                _estimator.Reset();
                break;
        }

        AssertPending(_estimator.Update(Observed with { RemainingEnergy = new(35_700) }));
    }

    private RuntimeEstimate SampleAfter(int minutes, int energy)
    {
        _clock.Advance(TimeSpan.FromMinutes(minutes));
        return _estimator.Update(Observed with { RemainingEnergy = new(energy) });
    }

    private static void AssertPending(RuntimeEstimate estimate) => Assert.IsType<PendingEstimate>(estimate.Value);

    private static TimeSpan Duration(RuntimeEstimate estimate, EstimateSource source)
    {
        var available = Assert.IsType<AvailableEstimate>(estimate.Value);
        Assert.Equal(source, available.Source);
        return available.Duration;
    }
}
