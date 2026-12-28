using Vire.Core;

var partial = new BatteryTelemetry(new PowerState.Discharging());
Check.Equal<BatteryPercentage?>(null, partial.Percentage);
Check.True(partial.State is PowerState.Discharging);
Check.Equal(0, new BatteryPercentage(0).Value);
Check.Equal(100, new BatteryPercentage(100).Value);
Check.Throws<ArgumentOutOfRangeException>(() => _ = new BatteryPercentage(101));
Check.Throws<ArgumentOutOfRangeException>(() => _ = new BatteryEnergy(-1));
Check.Throws<ArgumentOutOfRangeException>(() => _ = new DischargeRate(0));
Check.Throws<ArgumentOutOfRangeException>(() => _ = new DischargeRate(double.NaN));
Check.Equal(false, default(DischargeRate).IsValid);
Check.Throws<ArgumentOutOfRangeException>(() => _ = new AvailableEstimate(TimeSpan.Zero, EstimateSource.Windows));

RuntimeEstimate missing = default;
Check.True(missing.Value is null);
RuntimeEstimate available = new AvailableEstimate(TimeSpan.FromMinutes(40), EstimateSource.Windows);
Check.True(available is AvailableEstimate { Source: EstimateSource.Windows });

var clock = new ManualTimeProvider();
var estimator = new RuntimeEstimator(clock);
var discharge = partial with { RemainingEnergy = new(36_000), ReportedDischarge = new(8_000) };
Check.True(estimator.Update(discharge with { WindowsRuntime = TimeSpan.FromMinutes(99) })
    is AvailableEstimate { Source: EstimateSource.Windows });
Check.Equal(TimeSpan.FromHours(4.5), Duration(estimator.Update(discharge), EstimateSource.ReportedDischargeRate));
clock.Advance(TimeSpan.FromSeconds(20));
CheckSmoothed(20);
clock.Advance(TimeSpan.FromSeconds(70));
CheckSmoothed(90);
Check.True(estimator.Update(discharge with { ReportedDischarge = default(DischargeRate) }) is not AvailableEstimate);
Check.Equal(TimeSpan.FromHours(2.25),
    Duration(estimator.Update(discharge with { ReportedDischarge = new(16_000) }), EstimateSource.ReportedDischargeRate));
Check.True(estimator.Update(discharge with { WindowsRuntime = TimeSpan.FromSeconds(10) })
    is AvailableEstimate { Duration.TotalSeconds: 10 });
Check.True(estimator.Update(discharge with { WindowsRuntime = TimeSpan.FromDays(100) })
    is AvailableEstimate { Source: EstimateSource.ReportedDischargeRate });
estimator.Reset();
Check.True(estimator.Update(discharge with { ReportedDischarge = new(1) }) is not AvailableEstimate);

var observed = discharge with { ReportedDischarge = null };
estimator.Reset();
Check.True(estimator.Update(observed) is PendingEstimate);
clock.Advance(TimeSpan.FromMinutes(1));
Check.True(estimator.Update(observed with { RemainingEnergy = new(35_850) }) is PendingEstimate);
clock.Advance(TimeSpan.FromMinutes(1));
Check.Equal(TimeSpan.FromMinutes(238),
    Duration(estimator.Update(observed with { RemainingEnergy = new(35_700) }), EstimateSource.ObservedConsumption));
clock.Advance(TimeSpan.FromMinutes(2));
Check.True(Duration(estimator.Update(observed with { RemainingEnergy = new(35_100) }),
    EstimateSource.ObservedConsumption) < TimeSpan.FromHours(3));
clock.Advance(TimeSpan.FromMinutes(1));
Check.True(estimator.Update(observed) is PendingEstimate); // Material capacity increase.
for (int minute = 1; minute <= 5; minute++)
{
    clock.Advance(TimeSpan.FromMinutes(1));
    RuntimeEstimate flat = estimator.Update(observed);
    Check.True(minute < 5 ? flat is PendingEstimate : flat is UnavailableEstimate);
}
clock.Advance(TimeSpan.FromMinutes(1));
Check.True(estimator.Update(observed with { RemainingEnergy = new(35_850) })
    is AvailableEstimate { Source: EstimateSource.ObservedConsumption });
clock.Advance(TimeSpan.FromMinutes(3));
Check.True(estimator.Update(observed) is PendingEstimate);
Check.True(estimator.Update(observed with { RemainingEnergy = null }) is UnavailableEstimate);
Check.True(estimator.Update(observed) is PendingEstimate);
Check.True(estimator.Update(observed with { State = new PowerState.Connected() }) is UnavailableEstimate);
Check.True(estimator.Update(observed) is PendingEstimate);

Console.WriteLine("Core checks passed.");

void CheckSmoothed(double seconds)
{
    var rate = 16_000 - 8_000 * Math.Exp(-seconds / 120);
    var result = estimator.Update(discharge with { ReportedDischarge = new(16_000) });
    Check.True(Math.Abs(Duration(result, EstimateSource.ReportedDischargeRate).TotalHours - 36_000 / rate) < 0.00001);
}

static TimeSpan Duration(RuntimeEstimate estimate, EstimateSource source)
{
    if (estimate is AvailableEstimate availableEstimate)
    {
        Check.Equal(source, availableEstimate.Source);
        return availableEstimate.Duration;
    }

    throw new InvalidOperationException($"Expected an estimate from {source}.");
}
